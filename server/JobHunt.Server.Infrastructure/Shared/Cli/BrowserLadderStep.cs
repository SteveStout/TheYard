using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

namespace JobHunt.Server.Infrastructure.Shared.Cli;

/// <summary>
/// The browser retry ladder on the share (dispatch/browser_ladder.py), run as a process the way the canary runs the
/// program: one step a call, exit 0 when the browser answered and 1 while it waits, its state in
/// dispatch/browser-ladder.json, whose "next" says when the next check is due. The step runs with --program, so its
/// Chrome restart may run while this service is active (the run steps it only between lanes), and with the environment
/// the canary unit gives the probe (DOTNET_ROOT, DISPLAY, XAUTHORITY): with no DOTNET_ROOT the probe inside the step
/// cannot start the program and exits 150. A step that outlives ten minutes is killed and read as waiting.
/// </summary>
/// <param name="share">The share the dispatch folder is on.</param>
/// <param name="python">The Python to run under.</param>
public sealed class BrowserLadderStep(IShare share, string python) : IBrowserLadder
{
    /// <summary>The ladder, on the share.</summary>
    public const string Script = "dispatch/browser_ladder.py";

    /// <summary>The ladder's state file, on the share.</summary>
    public const string State = "dispatch/browser-ladder.json";

    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(10);

    /// <inheritdoc/>
    public async Task<LadderStep> StepAsync(bool fresh, CancellationToken ct)
    {
        var start = new ProcessStartInfo(python, Arguments(share.Full(Script), fresh))
        {
            WorkingDirectory = share.Full("dispatch"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach ((string name, string value) in ProbeEnvironment(Environment.GetEnvironmentVariable))
        {
            start.Environment[name] = value;
        }
        using var process = Process.Start(start) ?? throw new IOException($"{Script} did not start");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Longest);
        Task<string> errors = process.StandardError.ReadToEndAsync(limit.Token);
        string said;
        try
        {
            said = (await process.StandardOutput.ReadToEndAsync(limit.Token)).Trim();
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            return new LadderStep(false, $"the ladder step ran past {(int)Longest.TotalMinutes} minutes and was stopped", await NextAsync(ct));
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        string line = said.Length > 0 ? said : $"{Script} exit {process.ExitCode}: {(await errors).Trim()}";
        return new LadderStep(process.ExitCode == 0, line, await NextAsync(ct));
    }

    /// <summary>The step's arguments: isolated Python, the ladder, --program, and --fresh when asked.</summary>
    /// <param name="script">The ladder's real path.</param>
    /// <param name="fresh">True to drop a trusted pass first.</param>
    public static IReadOnlyList<string> Arguments(string script, bool fresh) =>
        fresh ? ["-I", script, "--program", "--fresh"] : ["-I", script, "--program"];

    /// <summary>The variables the canary unit gives the probe, each only where the service has none (canary.probe_env).</summary>
    /// <param name="read">Reads one of this process's variables.</param>
    public static IReadOnlyList<(string Name, string Value)> ProbeEnvironment(Func<string, string?> read)
    {
        string home = read("HOME") ?? string.Empty;
        var set = new List<(string, string)>();
        if (string.IsNullOrEmpty(read("DOTNET_ROOT")) && Directory.Exists($"{home}/.dotnet"))
        {
            set.Add(("DOTNET_ROOT", $"{home}/.dotnet"));
        }
        if (string.IsNullOrEmpty(read("DISPLAY")))
        {
            set.Add(("DISPLAY", ":0"));
        }
        if (string.IsNullOrEmpty(read("XAUTHORITY")))
        {
            set.Add(("XAUTHORITY", $"{home}/.Xauthority"));
        }
        return set;
    }

    /// <summary>The "next" time a state file names, or null when it names none or does not parse.</summary>
    /// <param name="json">The state file's text.</param>
    public static DateTimeOffset? Next(string json)
    {
        try
        {
            return JsonNode.Parse(json)?["next"]?.GetValue<string>() is { } next
                && DateTimeOffset.TryParse(next, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset due) ? due : null;
        }
        catch (Exception failure) when (failure is System.Text.Json.JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<DateTimeOffset?> NextAsync(CancellationToken ct)
    {
        try
        {
            return await share.ExistsAsync(State, ct) ? Next(await share.ReadAsync(State, ct)) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
