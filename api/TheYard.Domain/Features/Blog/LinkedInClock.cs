// The 60-day clock (ADR: LinkedIn posting through the self-serve API). LinkedIn gives a self-serve app no refresh token,
// so the token's own expiry is the clock: whole days left rounded up, amber from ten days left (day 50), lapsed at the
// expiry. The instant now is handed in; this ring never reads a clock.
namespace TheYard.Domain.Features.Blog;

/// <summary>Where a connection is on its 60 days.</summary>
public static class LinkedInClock
{
    /// <summary>Ten days before the expiry the card turns amber and the morning card speaks.</summary>
    public static readonly TimeSpan Warning = TimeSpan.FromDays(10);

    /// <summary>Whole days to the expiry, rounded up; the hour after a connect reads 60 and day 50 reads 10. Never below 0.</summary>
    /// <param name="expiresAt">The token's expiry.</param>
    /// <param name="now">The instant asked about.</param>
    public static int DaysLeft(DateTimeOffset expiresAt, DateTimeOffset now) =>
        now >= expiresAt ? 0 : (int)Math.Ceiling((expiresAt - now).TotalDays);

    /// <summary>True at or past the expiry.</summary>
    /// <param name="expiresAt">The token's expiry.</param>
    /// <param name="now">The instant asked about.</param>
    public static bool Lapsed(DateTimeOffset expiresAt, DateTimeOffset now) => now >= expiresAt;

    /// <summary>True with ten or fewer days left and not lapsed.</summary>
    /// <param name="expiresAt">The token's expiry.</param>
    /// <param name="now">The instant asked about.</param>
    public static bool Expiring(DateTimeOffset expiresAt, DateTimeOffset now) => !Lapsed(expiresAt, now) && DaysLeft(expiresAt, now) <= Warning.Days;

    /// <summary>Day 50: the expiry less ten days.</summary>
    /// <param name="expiresAt">The token's expiry.</param>
    public static DateTimeOffset ReconnectFrom(DateTimeOffset expiresAt) => expiresAt - Warning;

    /// <summary>The state the card and the morning card read: not_set_up, not_connected, connected, expiring or lapsed.</summary>
    /// <param name="setUp">The app's two values are set and the tables are there.</param>
    /// <param name="connection">The connection row, or null.</param>
    /// <param name="opens">Whether the sealed token opens with this process's key.</param>
    /// <param name="now">The instant asked about.</param>
    public static string State(bool setUp, LinkedInConnection? connection, bool opens, DateTimeOffset now) =>
        !setUp ? NotSetUp
            : connection is null ? NotConnected
            : !opens || Lapsed(connection.ExpiresAt, now) ? LapsedState
            : Expiring(connection.ExpiresAt, now) ? ExpiringState
            : Connected;

    /// <summary>The app's values are not set.</summary>
    public const string NotSetUp = "not_set_up";

    /// <summary>Set up, nobody pinned.</summary>
    public const string NotConnected = "not_connected";

    /// <summary>Day 0 to 49.</summary>
    public const string Connected = "connected";

    /// <summary>Day 50 to 59.</summary>
    public const string ExpiringState = "expiring";

    /// <summary>Past the expiry, or a row that will not open.</summary>
    public const string LapsedState = "lapsed";
}
