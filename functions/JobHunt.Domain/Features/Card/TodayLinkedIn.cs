// LinkedIn posting's one line on the morning card (TheYard's ADR: LinkedIn posting through the self-serve API). LinkedIn
// gives the posting app a 60-day token and no refresh, so from day 50 the card says to reconnect, with the one-tap link;
// past the expiry the line joins the NOT WORKING block; before the hookup it points at the hookup's steps. Connected,
// or the status not read, draws nothing. Every date comes from the site's answer; none is written here.
namespace JobHunt.Domain.Features.Card;

/// <summary>LinkedIn posting as GET /api/linkedin/status answered it: its state, the day the token runs out, and the reconnect link.</summary>
/// <param name="State">not_set_up, not_connected, connected, expiring or lapsed.</param>
/// <param name="ExpiresAt">The token's last day as the site writes it ("Fri, Jan 29, 2027"), or null.</param>
/// <param name="ReconnectUrl">The one-tap reconnect link.</param>
public sealed record LinkedInPosting(string State, string? ExpiresAt, string ReconnectUrl);

/// <summary>The morning card's LinkedIn posting line.</summary>
public static class TodayLinkedIn
{
    /// <summary>Steve's own hookup steps, which the line points at until the app is connected.</summary>
    public const string Hookup = @"J:\mentor\linkedinapi1129\STEVE-HOOKUP-STEPS.md";

    /// <summary>The line in the card's head after the NOT WORKING lines, with its blank line; empty when there is none.</summary>
    /// <param name="posting">The status, or null when it was not read.</param>
    public static string Section(LinkedInPosting? posting) => posting?.State switch
    {
        "expiring" => $"LinkedIn posting: reconnect by {posting.ExpiresAt} (one tap): {posting.ReconnectUrl}\n\n",
        "not_set_up" or "not_connected" => $"LinkedIn posting: your 15-minute hookup is waiting: {Hookup}\n\n",
        _ => string.Empty,
    };

    /// <summary>The NOT WORKING lines with LinkedIn posting's added when it has lapsed.</summary>
    /// <param name="lines">The open lines of dispatch/NOT-WORKING.md.</param>
    /// <param name="posting">The status, or null when it was not read.</param>
    public static IReadOnlyList<string> NotWorking(IReadOnlyList<string> lines, LinkedInPosting? posting) =>
        posting?.State == "lapsed" ? [.. lines, $"NOT WORKING: LinkedIn posting is on the browser until you reconnect: {posting.ReconnectUrl}"] : lines;
}
