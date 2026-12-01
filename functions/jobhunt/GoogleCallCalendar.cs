namespace JobHunt.Functions;

/// <summary>
/// The call watch's calendar (the Ats slice's ICallCalendar) over the card's Google Calendar read (CalendarWeek), joined
/// here in the host because the two slices never name each other. Read only.
/// </summary>
/// <param name="http">The client factory.</param>
/// <param name="deleted">Whether cancelled events are listed too, which only the replay asks for.</param>
public sealed class GoogleCallCalendar(IHttpClientFactory http, bool deleted = false) : ICallCalendar
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<BookedCall>?> CallsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) =>
        await CalendarWeek.ReadRangeAsync(http, from, to, deleted, ct) is { } calls ? [.. calls.Select(c => new BookedCall(c.At, c.Summary, c.Attendees))] : null;
}
