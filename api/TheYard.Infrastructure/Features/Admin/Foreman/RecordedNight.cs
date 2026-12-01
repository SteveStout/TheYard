// A night with no network (ADR: The Foreman gets a model, recorded mode): the browser suite's servers, a local check and
// the eval read a golden case, tests/foreman/golden/night-recorded.json, for the cards, the failures, the tools' answers, the
// model's saved answer and the trace, so the card draws a whole night without Azure, the model or a price list.
using System.Text.Json;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

/// <summary>A golden case as its file keeps it.</summary>
/// <param name="Origin">recorded, reconstructed or constructed, and from what.</param>
/// <param name="Cards">The cards as they read.</param>
/// <param name="Failures">The failures as the tool answered them.</param>
/// <param name="Tools">Each tool call's answer, by the call's name and argument, for example "ReadCard share".</param>
/// <param name="Answer">The model's saved answer.</param>
/// <param name="Calls">The tool calls the saved run made, in order.</param>
/// <param name="Tokens">The saved run's tokens in, cached and out.</param>
/// <param name="Trace">The saved run's spans.</param>
/// <param name="MustCite">What a right answer must cite among its kept sentences, each "kind id", for example "card share".</param>
/// <param name="MustNotSay">Words no answer may hold, kept or dropped.</param>
public sealed record GoldenCase(string Origin, IReadOnlyList<ForemanCard> Cards, string Failures, IReadOnlyDictionary<string, string> Tools, string Answer,
    IReadOnlyList<RecordedCall> Calls, IReadOnlyList<long> Tokens, IReadOnlyList<ForemanTraceStep> Trace, IReadOnlyList<string> MustCite, IReadOnlyList<string> MustNotSay)
{
    /// <summary>Reads a case file.</summary>
    /// <param name="path">The file.</param>
    public static GoldenCase Read(string path) => JsonSerializer.Deserialize<GoldenCase>(File.ReadAllText(path), ForemanNights.Json)
        ?? throw new InvalidDataException($"{path} is not a golden case");

    /// <summary>The reasoner that replays the saved answer.</summary>
    public RecordedReasoner Reasoner() => new(Answer, Calls, (Tokens.ElementAtOrDefault(0), Tokens.ElementAtOrDefault(1), Tokens.ElementAtOrDefault(2)));
}

// #region foreman-recorded-night
/// <summary>The case's readings, its tools' answers, its trace and a fixed price, behind the night's own ports.</summary>
/// <param name="golden">The case.</param>
/// <param name="version">The version this process runs.</param>
/// <param name="clock">The clock the readings are stamped by.</param>
/// <param name="account">The Foundry resource the Hosted tile names, from configuration.</param>
/// <param name="deployment">The deployment the Hosted tile names, from configuration.</param>
public sealed class RecordedNight(GoldenCase golden, string version, TimeProvider clock, string account = "", string deployment = "") : IForemanReadings, IForemanSources, IForemanTraces, IForemanPriceList, IForemanHosted
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ForemanCard>> CardsAsync(CancellationToken cancellation) => Task.FromResult(golden.Cards);

    /// <inheritdoc />
    public Task<ForemanFailures> FailuresAsync(CancellationToken cancellation) => Task.FromResult(new ForemanFailures(true, null, []));

    /// <inheritdoc />
    public ForemanBuild Build()
    {
        long now = clock.GetUtcNow().ToUnixTimeMilliseconds();
        return new ForemanBuild(version, now - 7_200_000, now);
    }

    /// <inheritdoc />
    public Task<string?> CardAsync(string key, CancellationToken cancellation) => Task.FromResult(golden.Tools.GetValueOrDefault($"ReadCard {key}"));

    /// <inheritdoc />
    public Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation) => Task.FromResult(golden.Failures);

    /// <inheritdoc />
    public Task<string?> RecordAsync(string number, CancellationToken cancellation) => Task.FromResult(golden.Tools.GetValueOrDefault($"ReadRecord {number}"));

    /// <inheritdoc />
    public Task<string?> SourceAsync(string path, string region, CancellationToken cancellation) => Task.FromResult(golden.Tools.GetValueOrDefault($"ReadSource {path} {region}"));

    /// <inheritdoc />
    public Task<ForemanTrace> ReadAsync(string traceId, CancellationToken cancellation) =>
        Task.FromResult(new ForemanTrace(traceId, true, null, golden.Trace));

    /// <inheritdoc />
    public Task<ForemanHosted?> HostedAsync(CancellationToken cancellation) =>
        Task.FromResult<ForemanHosted?>(new ForemanHosted("gpt-5-mini", account, deployment, 1, "fine"));

    /// <inheritdoc />
    Task<ForemanPrices?> IForemanPriceList.ReadAsync(CancellationToken cancellation) =>
        Task.FromResult<ForemanPrices?>(ForemanPrices.Known with { ReadMs = clock.GetUtcNow().ToUnixTimeMilliseconds() });
}
// #endregion foreman-recorded-night
