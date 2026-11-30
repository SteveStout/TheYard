// What GET /api/linkedin/status answers (ADR: LinkedIn posting through the self-serve API): the state and its tone, every
// sentence and date the card shows, in Central time and the mockups' words, so the page types only its title, What this
// shows, the button labels, the foot line and the result strip. Never the token, the sub or a secret.
using System.Globalization;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>The LinkedIn posting card's reading.</summary>
/// <param name="State">not_set_up, not_connected, connected, expiring or lapsed.</param>
/// <param name="Tone">info, good, warn or bad.</param>
/// <param name="Line">The sentence beside the pill.</param>
/// <param name="Facts">The ten readings, in the card's order.</param>
/// <param name="OperatorNote">The muted sentence under the operator's buttons.</param>
/// <param name="Connected">True when posts go by the API now.</param>
/// <param name="OwnerName">Whose account is pinned, or null.</param>
/// <param name="ConnectedAt">"Mon, Nov 30, 2026", or null.</param>
/// <param name="ExpiresAt">"Fri, Jan 29, 2027", or null.</param>
/// <param name="DaysLeft">Whole days to the expiry, rounded up, or null.</param>
/// <param name="ReconnectFrom">Day 50's date, or null.</param>
/// <param name="ReconnectUrl">The public reconnect link.</param>
/// <param name="IcsUrl">The day-50 calendar file.</param>
/// <param name="ApiVersion">"2026-11".</param>
public sealed record LinkedInStatus(
    string State, string Tone, string Line, IReadOnlyList<KeyValuePair<string, string>> Facts, string OperatorNote, bool Connected,
    string? OwnerName, string? ConnectedAt, string? ExpiresAt, int? DaysLeft, string? ReconnectFrom, string ReconnectUrl, string IcsUrl, string ApiVersion);

/// <summary>Writes the status from the connection, in the card's words.</summary>
public static class LinkedInStatusWords
{
    /// <summary>A date as the card writes it, in Central time: "Fri, Jan 29, 2027".</summary>
    /// <param name="at">The instant.</param>
    public static string Day(DateTimeOffset at) =>
        TimeZoneInfo.ConvertTime(at, LinkedInTools.Central).ToString("ddd, MMM d, yyyy", CultureInfo.InvariantCulture);

    /// <summary>The status for what is kept now.</summary>
    /// <param name="app">The app's values and the origin.</param>
    /// <param name="ready">Whether the tables are there.</param>
    /// <param name="connection">The connection row, or null.</param>
    /// <param name="opens">Whether its token opens with this process's key.</param>
    /// <param name="last">The newest post the API sent, or null.</param>
    /// <param name="now">The instant now.</param>
    public static LinkedInStatus Of(LinkedInApp app, bool ready, LinkedInConnection? connection, bool opens, LinkedInLastPost? last, DateTimeOffset now)
    {
        bool setUp = app.SetUp && ready;
        string state = LinkedInClock.State(setUp, connection, opens, now);
        bool live = state is LinkedInClock.Connected or LinkedInClock.ExpiringState;
        int? days = connection is null ? null : LinkedInClock.DaysLeft(connection.ExpiresAt, now);
        DateTimeOffset? lapsedOn = connection is null ? null : connection.ExpiresAt < now ? connection.ExpiresAt : now;
        string? good = connection is null ? null : Day(connection.ExpiresAt);
        string? from = connection is null ? null : Day(LinkedInClock.ReconnectFrom(connection.ExpiresAt));
        const string Yes = "Reconnect any day. While the yes is still good, LinkedIn skips its Allow screen, so it is one tap.";
        var (tone, line, note) = state switch
        {
            LinkedInClock.NotSetUp => ("info", "Not set up yet. Posts go out by the browser.",
                "Waiting on the app's two values, LINKEDIN_CLIENT_ID and LINKEDIN_CLIENT_SECRET, in GitHub's repository secrets. The next roll after that reads them."),
            LinkedInClock.NotConnected => ("info", "Set up, not connected yet. Posts go out by the browser.",
                "LinkedIn asks you to allow TheYard Publisher. That pins your account: after it, only your account can reconnect."),
            LinkedInClock.Connected => ("good", $"Connected. {Days(days ?? 0)} left.", Yes),
            LinkedInClock.ExpiringState => ("warn", $"Reconnect by {good}. {Days(days ?? 0)} left.", Yes),
            _ => ("bad", $"Lapsed on {Day(lapsedOn ?? now)}. Posts go out by the browser until you reconnect.",
                "LinkedIn will show its Allow screen this time. Tap Allow and posting is back on the API."),
        };
        bool lapsed = state == LinkedInClock.LapsedState;
        KeyValuePair<string, string>[] facts =
        [
            new("Posts go out by", live ? "LinkedIn's API" : "The browser"),
            new("LinkedIn app", app.SetUp ? "Set up" : "Not set up yet"),
            new("Connected as", connection?.OwnerName ?? "Nobody yet"),
            new("Connected on", connection is null ? "Not yet" : Day(connection.ConnectedAt)),
            new("Good until", connection is null ? "Not connected" : lapsed ? $"Lapsed {Day(lapsedOn ?? now)}" : good!),
            new("Reconnect from", connection is null ? "Not connected" : lapsed ? "Now" : from!),
            new("Carousel upload", connection?.DocumentsAllowed switch
            {
                true => "Allowed, checked at connect",
                false => "Refused, the carousel goes by the browser",
                null => "Not checked yet",
            }),
            new("First comment", connection?.CommentRoute switch
            {
                "rest" or "v2" => "By the API",
                "browser" => "By the browser",
                _ => "Not tried yet",
            }),
            new("Last post sent", last is null ? "None yet" : $"{Day(last.PostedAt)}: {last.Title}"),
            new("LinkedIn API version", LinkedInApi.VersionLabel),
        ];
        return new LinkedInStatus(state, tone, line, facts, note, live, connection?.OwnerName,
            connection is null ? null : Day(connection.ConnectedAt), good, connection is null ? null : days, from,
            app.Reconnect, app.Reminder, LinkedInApi.VersionLabel);
    }

    /// <summary>"60 days", "1 day".</summary>
    private static string Days(int days) => days == 1 ? "1 day" : string.Create(CultureInfo.InvariantCulture, $"{days} days");
}
