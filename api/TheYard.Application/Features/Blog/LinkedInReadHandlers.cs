// The two public reads of LinkedIn posting (ADR: LinkedIn posting through the self-serve API): the card's status, kept
// for half a minute and dropped on every connect and publish, and the day-50 calendar file. Neither reads LinkedIn.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>The card's status; nothing to ask beyond the asking.</summary>
public sealed record ReadLinkedInStatusQuery;

/// <summary>The LinkedIn posting card's status.</summary>
/// <param name="reader">Where the connection is kept.</param>
/// <param name="tools">The app, the seal, the clock and the status's copy.</param>
public sealed class ReadLinkedInStatusHandler(ILinkedInReader reader, LinkedInTools tools) : IQueryHandler<ReadLinkedInStatusQuery, LinkedInStatus>
{
    /// <summary>The status, from the half-minute copy when it is fresh.</summary>
    /// <param name="query">The read.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInStatus> HandleAsync(ReadLinkedInStatusQuery query, CancellationToken cancellation)
    {
        var now = tools.Now;
        if (tools.Statuses.Fresh(now) is { } kept)
        {
            return kept;
        }
        bool ready = await reader.ReadyAsync(cancellation);
        var connection = ready ? await reader.ConnectionAsync(cancellation) : null;
        bool opens = connection is not null && tools.Seal.Open(connection.SealedToken, connection.Nonce) is not null;
        var last = ready ? await reader.LastPostAsync(cancellation) : null;
        var status = LinkedInStatusWords.Of(tools.App, ready, connection, opens, last, now);
        tools.Statuses.Hold(status, now);
        return status;
    }
}

/// <summary>The day-50 calendar file; nothing to ask beyond the asking.</summary>
public sealed record ReadLinkedInReminderQuery;

/// <summary>The .ics for the connection kept now.</summary>
/// <param name="reader">Where the connection is kept.</param>
/// <param name="tools">The app and the clock.</param>
public sealed class ReadLinkedInReminderHandler(ILinkedInReader reader, LinkedInTools tools) : IQueryHandler<ReadLinkedInReminderQuery, string?>
{
    /// <summary>The calendar, or null when nobody is connected.</summary>
    /// <param name="query">The read.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<string?> HandleAsync(ReadLinkedInReminderQuery query, CancellationToken cancellation)
    {
        if (!tools.App.SetUp || !await reader.ReadyAsync(cancellation) || await reader.ConnectionAsync(cancellation) is not { } connection)
        {
            return null;
        }
        return LinkedInReminder.Calendar(connection.ExpiresAt, tools.App.Reconnect, LinkedInTools.Central, tools.Now);
    }
}
