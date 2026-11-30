// What this site asks of LinkedIn's self-serve API (ADR: LinkedIn posting through the self-serve API): the scopes, the
// version header, the addresses, and the authorize address a connect is sent to. One place, so a scope is never asked
// twice in two spellings: asking for a different scope than the one granted invalidates every token held.
using System.Globalization;

namespace TheYard.Domain.Features.Blog;

/// <summary>LinkedIn's addresses, scopes and version, as this site calls them.</summary>
public static class LinkedInApi
{
    /// <summary>The scopes, exactly these and never more: Sign In with LinkedIn using OpenID Connect, and Share on LinkedIn.</summary>
    public const string Scopes = "openid profile w_member_social";

    /// <summary>
    /// The LinkedIn-Version header every versioned call carries. Read from LinkedIn's docs at version "2026-11" on
    /// "Sun 29 Nov 2026"; a version lives about a year ("2026-01" retires on "15 Jan 2027"), so this is bumped before
    /// "Nov 2027", and a call LinkedIn answers as a retired version refuses with version_retired.
    /// </summary>
    public const string Version = "202611";

    /// <summary>The version as the card shows it.</summary>
    public static string VersionLabel => string.Create(CultureInfo.InvariantCulture, $"{Version[..4]}-{Version[4..]}");

    /// <summary>Where a member is sent to say yes.</summary>
    public const string AuthorizeAddress = "https://www.linkedin.com/oauth/v2/authorization";

    /// <summary>Where a code is traded for the 60-day token.</summary>
    public const string TokenAddress = "https://www.linkedin.com/oauth/v2/accessToken";

    /// <summary>The member the token belongs to: sub and name.</summary>
    public const string UserInfoAddress = "https://api.linkedin.com/v2/userinfo";

    /// <summary>The versioned API's root.</summary>
    public const string RestRoot = "https://api.linkedin.com/rest";

    /// <summary>The older comment route, tried once when the versioned one is refused.</summary>
    public const string V2Root = "https://api.linkedin.com/v2";

    /// <summary>The site's own route LinkedIn sends the member back to.</summary>
    public const string CallbackPath = "/api/linkedin/callback";

    /// <summary>The public reconnect link.</summary>
    public const string ReconnectPath = "/api/linkedin/connect";

    /// <summary>The day-50 calendar reminder.</summary>
    public const string ReminderPath = "/api/linkedin/reminder.ics";

    /// <summary>The Admin card a callback returns to.</summary>
    public const string CardPath = "/?view=admin&card=linkedin";

    /// <summary>The authorize address for one attempt.</summary>
    /// <param name="clientId">The app's client id.</param>
    /// <param name="redirect">The callback, built from the canonical origin.</param>
    /// <param name="state">The attempt's state, sent as it is and kept only as its hash.</param>
    public static string Authorize(string clientId, string redirect, string state) =>
        AuthorizeAddress + "?response_type=code"
            + "&client_id=" + Uri.EscapeDataString(clientId)
            + "&redirect_uri=" + Uri.EscapeDataString(redirect)
            + "&state=" + Uri.EscapeDataString(state)
            + "&scope=" + Uri.EscapeDataString(Scopes);

    /// <summary>The card's address with a callback's result: ok, wrong_account or error, and a reason code.</summary>
    /// <param name="origin">The canonical origin, or empty for the root of whichever site.</param>
    /// <param name="result">ok, wrong_account or error.</param>
    /// <param name="reason">A code from <see cref="LinkedInReasons"/>, or null.</param>
    public static string Return(string origin, string result, string? reason) =>
        origin + CardPath + "&linkedin=" + result + (reason is null ? "" : "&reason=" + reason);

    /// <summary>The public address of a LinkedIn post by its urn.</summary>
    /// <param name="urn">urn:li:share:... or urn:li:ugcPost:...</param>
    public static string PostAddress(string urn) => "https://www.linkedin.com/feed/update/" + urn + "/";

    /// <summary>The author urn of a member by the sub userinfo answered.</summary>
    /// <param name="sub">The member's id for this app.</param>
    public static string Person(string sub) => "urn:li:person:" + sub;
}

/// <summary>The reason codes a callback writes into the card's address; the page maps each to its own sentence.</summary>
public static class LinkedInReasons
{
    /// <summary>LinkedIn's two cancel errors.</summary>
    public const string Denied = "denied";

    /// <summary>A missing, stale or reused state, or a pin without its cookie.</summary>
    public const string State = "state";

    /// <summary>The public link before anybody was pinned.</summary>
    public const string FirstConnect = "first_connect";

    /// <summary>The app's two values are not set.</summary>
    public const string NotSetUp = "not_set_up";

    /// <summary>The token or userinfo call failed.</summary>
    public const string LinkedIn = "linkedin";

    /// <summary>The cancel errors LinkedIn sends back with the state.</summary>
    public static bool IsCancel(string? error) => error is "user_cancelled_login" or "user_cancelled_authorize";
}
