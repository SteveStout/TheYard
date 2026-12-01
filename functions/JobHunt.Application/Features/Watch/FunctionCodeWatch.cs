using System.Globalization;
using System.Text.Json;
using JobHunt.Domain.Features.Watch;
using JobHunt.Domain.Shared.Clock;
using JobHunt.Domain.Shared.Tracker;

namespace JobHunt.Application.Features.Watch;

/// <summary>
/// W19 (<see cref="FunctionCode"/>) for one tick: reads main's newest functions/ commit, GitHub's compare and the deploy
/// runs only as far as the judgment needs them, writes the reading the health route answers, and in mode on starts the
/// deploy once a commit and tells an hour later. Every GitHub read is anonymous, as W9's are: the repository is public.
/// </summary>
/// <param name="store">The share.</param>
/// <param name="web">The public reads.</param>
/// <param name="deploy">The deploy's start.</param>
/// <param name="running">The commit this Function was published from, the one its health route answers.</param>
public sealed class FunctionCodeWatch(IMergeStore store, IWatchWeb web, IFunctionDeploy deploy, string? running)
{
    /// <summary>The deploy workflow's runs page, the NOT WORKING line's link when no run is listed.</summary>
    public const string Runs = "https://github.com/SteveStout/TheYard/actions/workflows/deploy-function.yml";

    private static readonly string[] Live = ["queued", "in_progress", "waiting", "requested", "pending"];
    private string? _main;
    private DateTimeOffset? _mainAt;
    private string _link = Runs;

    /// <summary>Reads W19 and writes the reading the health route answers.</summary>
    /// <param name="now">The tick's instant.</param>
    /// <param name="ct">Stops the reads.</param>
    public async Task<WatchResult> ReadAsync(DateTimeOffset now, CancellationToken ct)
    {
        string repo = WatchPass.Repo;
        using (var commits = await web.GetAsync($"{repo}/commits?sha=main&path=functions&per_page=1", ct))
        {
            var newest = commits?.RootElement is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() > 0 ? list[0] : default;
            _main = newest.ValueKind == JsonValueKind.Object && newest.TryGetProperty("sha", out var sha) ? sha.GetString() : null;
            _mainAt = newest.ValueKind == JsonValueKind.Object && newest.TryGetProperty("commit", out var c) && c.TryGetProperty("committer", out var who)
                && who.TryGetProperty("date", out var d) && DateTimeOffset.TryParse(d.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;
        }
        bool? holds = null, deploying = null;
        if (_main is not null && running is not null && !FunctionCode.Same(running, _main))
        {
            using var compare = await web.GetAsync($"{repo}/compare/{_main}...{running}", ct);
            holds = compare?.RootElement.TryGetProperty("status", out var status) == true ? status.GetString() is "identical" or "ahead" : null;
            if (holds != true && !(_mainAt is { } made && now - made < FunctionCode.Deploying))
            {
                using var runs = await web.GetAsync($"{repo}/actions/workflows/deploy-function.yml/runs?per_page=10", ct);
                if (runs is not null && runs.RootElement.TryGetProperty("workflow_runs", out var list) && list.ValueKind == JsonValueKind.Array)
                {
                    deploying = list.EnumerateArray().Any(r => r.TryGetProperty("status", out var s) && Live.Contains(s.GetString()));
                    _link = list.EnumerateArray().Select(r => r.TryGetProperty("html_url", out var u) ? u.GetString() : null).FirstOrDefault(u => u is not null) ?? Runs;
                }
            }
        }
        var result = FunctionCode.Judge(running, _main, _mainAt, holds, deploying, now);
        await store.EnsureFolderAsync("dispatch/watch", ct);
        await store.WriteAsync(MergePaths.Temp(FunctionCode.File), TrackerCsvText.Encode(FunctionCode.Row(result, running, _main, CentralClock.Local(now))), ct);
        await store.ReplaceAsync(MergePaths.Temp(FunctionCode.File), FunctionCode.File, ct);
        return result;
    }

    /// <summary>
    /// The heal for the tick's W19: starts the deploy of main's functions commit once (only when heal_mode is on), and an
    /// hour on answers the NOT WORKING line. Answers the HEALED.md lines and the NOT WORKING lines.
    /// </summary>
    /// <param name="results">The tick's readings.</param>
    /// <param name="live">Whether policy.json's heal_mode is on.</param>
    /// <param name="now">The tick's instant.</param>
    /// <param name="ct">Stops the writes.</param>
    public async Task<(IReadOnlyList<string> Healed, IReadOnlyList<string> NotWorking)> HealAsync(IReadOnlyList<WatchResult> results, bool live, DateTimeOffset now, CancellationToken ct)
    {
        if (results.FirstOrDefault(r => r.Test == FunctionCode.Test) is not { } result || _main is not { } main || running is null)
        {
            return ([], []);
        }
        string log = await store.ExistsAsync(FunctionCode.Log, ct) ? TrackerCsvText.Decode(await store.ReadAsync(FunctionCode.Log, ct)) : string.Empty;
        switch (FunctionCode.Step(result, main, log, now))
        {
            case FunctionCodeStep.Start:
                string answer = live ? await StartAsync(main, ct) : "not started: heal_mode is not on";
                await store.EnsureFolderAsync("dispatch/watch", ct);
                await store.AppendAsync(FunctionCode.Log, TrackerCsvText.Encode(FunctionCode.LogLine(main, now, answer)), ct);
                string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                return ([$"- {at} CST | {FunctionCode.Test} {FunctionCode.Name} | {result.Number} ({FunctionCode.Source}) | 4 deploy | deploy-function.yml for {FunctionCode.Short(main)}: {answer}; sig=watch:{HealLadder.Key($"{FunctionCode.Test} {FunctionCode.Name}")}"], []);
            case FunctionCodeStep.Tell:
                return ([], [FunctionCode.NotWorking(running, main, _mainAt, _link)]);
            default:
                return ([], []);
        }
    }

    private async Task<string> StartAsync(string main, CancellationToken ct)
    {
        try
        {
            return await deploy.StartAsync(main, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A start that threw is logged like a refused one: the hour still runs, and the NOT WORKING line follows it.
            return $"dispatch deploy-function failed ({ex.GetType().Name})";
        }
    }
}
