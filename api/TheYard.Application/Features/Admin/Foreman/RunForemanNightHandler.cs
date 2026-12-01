using System.Text.Json;
using TheYard.Application.Shared;

namespace TheYard.Application.Features.Admin.Foreman;

/// <summary>Runs one night of the Foreman.</summary>
/// <param name="Again">True when the operator asks for tonight's night again, inside the three attempts.</param>
public sealed record RunForemanNightCommand(bool Again);

/// <summary>What a run did.</summary>
/// <param name="Night">The night.</param>
/// <param name="Status">done, skipped or failed for a run that ran; taken, kept or spent when it did not.</param>
/// <param name="Note">Why, in a sentence, or null.</param>
public sealed record ForemanRunResult(string Night, string Status, string? Note);

/// <summary>What one night reads and asks.</summary>
/// <param name="Readings">The cards, the failures and the build.</param>
/// <param name="Sources">What the tools read.</param>
/// <param name="Reasoner">The model rung.</param>
/// <param name="PriceList">The Azure Retail Prices API.</param>
public sealed record ForemanNightParts(IForemanReadings Readings, IForemanSources Sources, IReasoner Reasoner, IForemanPriceList PriceList);

// #region foreman-night
/// <summary>
/// One night (ADR: The Foreman gets a model). The night's row is the lease; code computes rung 0's page, reads the
/// prices, stops at $4.00 in the month, asks the agent with its four tools, admits what holds and keeps the page.
/// Nothing it does writes outside schema foreman, and nothing it does acts.
/// </summary>
/// <param name="parts">What the night reads and asks.</param>
/// <param name="store">The kept nights.</param>
/// <param name="clock">The night's clock.</param>
public sealed class RunForemanNightHandler(ForemanNightParts parts, IForemanStore store, TimeProvider clock) : ICommandHandler<RunForemanNightCommand, ForemanRunResult>
{
    /// <summary>Runs the night the clock is in, when it is missing, stale, failed, or asked for again.</summary>
    /// <param name="command">Whether the operator asked for it again.</param>
    /// <param name="cancellation">The service's or the request's cancellation.</param>
    public async Task<ForemanRunResult> HandleAsync(RunForemanNightCommand command, CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        var night = ForemanNights.NightOf(now);
        string key = night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var build = parts.Readings.Build();
        var kept = await store.RunAsync(night, cancellation);
        var start = new ForemanRun(night, (kept?.Attempt ?? 0) + 1, "running", now.ToUnixTimeMilliseconds(), null, build.Version, 0, 0, 0, 0, 0, ForemanPrices.Known, null, null, null);
        if (kept is null ? !await store.StartAsync(start, cancellation) : !Retakeable(kept, command.Again, now.ToUnixTimeMilliseconds()) || !await store.RetakeAsync(start, cancellation))
        {
            return new ForemanRunResult(key, kept is null ? "taken" : kept.Attempt >= ForemanNights.Attempts ? "spent" : "kept", null);
        }
        try
        {
            return await RunAsync(start, key, cancellation);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            string note = $"The run failed: {ex.GetType().Name}.";
            await store.FinishAsync(start with { Status = "failed", FinishedMs = clock.GetUtcNow().ToUnixTimeMilliseconds(), Note = note }, [], CancellationToken.None);
            return new ForemanRunResult(key, "failed", note);
        }
    }

    /// <summary>Whether a kept night may be taken again: failed, cut off by a roll, or asked for, inside three attempts.</summary>
    /// <param name="kept">The night's row.</param>
    /// <param name="again">Whether the operator asked.</param>
    /// <param name="nowMs">Now.</param>
    public static bool Retakeable(ForemanRun kept, bool again, long nowMs) =>
        kept.Attempt < ForemanNights.Attempts
        && (kept.Status == "failed" || (kept.Status == "running" && nowMs - kept.StartedMs > ForemanNights.StaleMs) || (again && kept.Status is "done" or "skipped"));

    private async Task<ForemanRunResult> RunAsync(ForemanRun run, string key, CancellationToken cancellation)
    {
        var cards = await parts.Readings.CardsAsync(cancellation);
        var page = ForemanPages.Compose(cards, await parts.Readings.FailuresAsync(cancellation), parts.Readings.Build());
        var gaps = new List<string>();
        var prices = await parts.PriceList.ReadAsync(cancellation);
        if (prices is not null)
        {
            await store.KeepPricesAsync(prices, cancellation);
        }
        prices ??= await store.PricesAsync(cancellation);
        long nowMs = clock.GetUtcNow().ToUnixTimeMilliseconds();
        if (prices is null || nowMs - prices.ReadMs > 86_400_000)
        {
            gaps.Add(prices is null
                ? "The price list: not read, so tonight's cost is reckoned at the prices this build carries."
                : "The price list: not read tonight, so tonight's cost is reckoned at the last good read, more than a day old.");
        }
        run = run with { Prices = prices ?? ForemanPrices.Known };

        decimal month = ForemanNights.MonthCost(await store.RecentAsync(31, cancellation), run.Night);
        if (month >= ForemanNights.MonthStop)
        {
            gaps.Add($"The model: skipped, because the month's model cost reached ${month:0.00} and the stop is ${ForemanNights.MonthStop:0.00}.");
            var skipped = ForemanPages.WithAgent(page, key, null, gaps);
            await store.FinishAsync(run with { Status = "skipped", FinishedMs = clock.GetUtcNow().ToUnixTimeMilliseconds(), PageJson = JsonSerializer.Serialize(skipped, ForemanNights.Json), Note = gaps[^1] }, [], cancellation);
            return new ForemanRunResult(key, "skipped", gaps[^1]);
        }

        var tools = new ForemanToolbox(parts.Sources, [.. cards.Select(card => card.Key)], clock);
        var night = new ForemanNight(key, cards, page.Markdown);
        var answer = await parts.Reasoner.ReasonAsync(ForemanInstructions.Ask(night), tools, cancellation);
        var (agent, findings, why) = await AdmitAsync(answer.Text, night, tools.Calls, page.Cause, cancellation);
        if (why is not null)
        {
            gaps.Add($"The agent: no sentence held, so the cause is code's ({why}).");
        }
        var done = ForemanPages.WithAgent(page, key, agent, gaps);
        await store.FinishAsync(run with
        {
            Status = "done",
            FinishedMs = clock.GetUtcNow().ToUnixTimeMilliseconds(),
            TokensIn = answer.TokensIn,
            TokensCached = answer.TokensCached,
            TokensOut = answer.TokensOut,
            ToolCalls = tools.Calls.Count,
            Retries = answer.Retries,
            TraceId = answer.TraceId,
            PageJson = JsonSerializer.Serialize(done, ForemanNights.Json),
        }, findings, cancellation);
        return new ForemanRunResult(key, "done", why);
    }

    private async Task<(ForemanAgentView? Agent, IReadOnlyList<ForemanFinding> Findings, string? Why)> AdmitAsync(string text, ForemanNight night, IReadOnlyList<ForemanToolCall> calls, string lead, CancellationToken cancellation)
    {
        if (ForemanCheck.Parse(text) is not { } answer)
        {
            return (null, [], "the answer was not in the shape asked for");
        }
        var records = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string number in ForemanCheck.RecordsToRead(answer, calls))
        {
            if (await parts.Sources.RecordAsync(number, cancellation) is { } record)
            {
                records[number] = record;
            }
        }
        var admitted = ForemanCheck.Admit(answer, night, calls, records);
        var kept = admitted.Claims.Select(claim => claim.Ordinal).ToHashSet();
        var findings = answer.Claims.Select((claim, at) => new ForemanFinding(0, at + 1, Cut(ForemanCheck.Collapse(claim.Text), 400),
            JsonSerializer.Serialize(claim.Citations, ForemanNights.Json), kept.Contains(at + 1))).ToList();
        var claims = admitted.Claims.Select(claim => new ForemanClaimView(claim.Ordinal, claim.Text, claim.Citations)).ToList();
        if (claims.Count == 0)
        {
            return (null, findings, admitted.Reasons.FirstOrDefault() ?? "the answer held no sentence");
        }
        var agent = new ForemanAgentView(admitted.Confidence, admitted.SourcesChecked, admitted.Dropped, admitted.Confidence == "low" ? lead : null, claims);
        return (agent, findings, null);
    }

    private static string Cut(string text, int most) => text.Length <= most ? text : text[..most];
}
// #endregion foreman-night
