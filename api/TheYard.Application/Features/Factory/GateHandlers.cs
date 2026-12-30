// The releases route's query and handler (ADR: The factory page leads with the gates), a query by rule 7 of ADR: The
// onion cut into vertical slices. The gate's files are read through a port, the every-page reading through another,
// and the Domain's board builds the answer; the page reads it once a visit, never on the factory's 30 second poll.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Factory;

namespace TheYard.Application.Features.Factory;

/// <summary>Port: the gate's checked-in files, read again only when one changes.</summary>
public interface IGateLedger
{
    /// <summary>The gates, every release's card, the stopped runs without their lanes, CodeRabbit's rows and the quality history.</summary>
    GateFiles Read();
}

/// <summary>Port: the every-page reading this process last took.</summary>
public interface IPageCheck
{
    /// <summary>How many addresses answered of how many, and when; null before the first sweep.</summary>
    GatePages? Last();
}

/// <summary>Builds the releases route's answer.</summary>
/// <param name="ledger">The gate's files.</param>
/// <param name="pages">The every-page reading.</param>
/// <param name="live">The release this process serves.</param>
/// <param name="clock">This process's clock.</param>
public sealed class ReadReleasesHandler(IGateLedger ledger, IPageCheck pages, GateLive live, TimeProvider clock) : IQueryHandler<ReadReleasesQuery, GateReleasesView>
{
    /// <summary>The gates, the counts, a page of cards and the rest, for the query.</summary>
    /// <param name="query">The page of cards, the release and the stopped run asked for.</param>
    /// <param name="cancellation">Stops the read; the files are read at once.</param>
    public Task<GateReleasesView> HandleAsync(ReadReleasesQuery query, CancellationToken cancellation) =>
        Task.FromResult(GateBoard.Build(ledger.Read(), live, pages.Last(), new GateQuery(query.Before, query.Count, query.Release, query.Run), clock.GetUtcNow()));
}

/// <summary>One read of the releases.</summary>
/// <param name="Before">The version older cards end before; null for the newest.</param>
/// <param name="Count">How many cards; null for the board's page.</param>
/// <param name="Release">The release whose card a release page draws; null for none.</param>
/// <param name="Run">The stopped run a stopped page draws; null for none.</param>
public sealed record ReadReleasesQuery(string? Before, int? Count, string? Release, long? Run);
