// The connect and reconnect (ADR: LinkedIn posting through the self-serve API). A connect with the operator's key pins
// the account LinkedIn comes back with; the public link renews only that account's token, so it is safe in an email
// or a calendar. The state is 32 random bytes kept as its hash for ten minutes and used once; a pin also needs the
// cookie the keyed connect set. After a token is kept, one upload-slot call says whether the carousel can go by the API.
using System.Security.Cryptography;
using System.Text;
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>Begins a connect.</summary>
/// <param name="Keyed">True for the operator's connect, which pins; false for the public reconnect link.</param>
/// <param name="Host">The host the request arrived on, for the keyed connect's canonical-name check.</param>
public sealed record StartLinkedInConnectCommand(bool Keyed, string Host);

/// <summary>Where a connect goes: LinkedIn's authorize address with the pin cookie, the card with a result, or a refusal.</summary>
/// <param name="Authorize">LinkedIn's authorize address for this attempt.</param>
/// <param name="Cookie">The pin cookie's value; null for a reconnect.</param>
/// <param name="ReturnTo">The card's address with a result, for the public link when it cannot start.</param>
/// <param name="Refused">The keyed connect's sentence when it cannot start.</param>
public sealed record LinkedInStart(string? Authorize, string? Cookie = null, string? ReturnTo = null, string? Refused = null);

/// <summary>Begins a connect or reconnect.</summary>
/// <param name="store">Where the attempt is kept.</param>
/// <param name="tools">The app, the clock.</param>
public sealed class StartLinkedInConnectHandler(ILinkedInStore store, LinkedInTools tools) : ICommandHandler<StartLinkedInConnectCommand, LinkedInStart>
{
    /// <summary>The attempt's next address.</summary>
    /// <param name="command">Which connect.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInStart> HandleAsync(StartLinkedInConnectCommand command, CancellationToken cancellation)
    {
        var app = tools.App;
        bool setUp = app.SetUp && await store.ReadyAsync(cancellation);
        if (command.Keyed)
        {
            if (!setUp)
            {
                return new LinkedInStart(null, Refused: "The LinkedIn app is not set up yet.");
            }
            if (app.Origin.Length > 0 && !string.Equals(new Uri(app.Origin).Host, command.Host, StringComparison.OrdinalIgnoreCase))
            {
                return new LinkedInStart(null, Refused: $"Connect from {app.Origin}.");
            }
        }
        else if (!setUp)
        {
            return new LinkedInStart(null, ReturnTo: LinkedInApi.Return(app.Origin, "error", LinkedInReasons.NotSetUp));
        }
        else if (await store.ConnectionAsync(cancellation) is null)
        {
            return new LinkedInStart(null, ReturnTo: LinkedInApi.Return(app.Origin, "error", LinkedInReasons.FirstConnect));
        }
        string state = Random();
        string? cookie = command.Keyed ? Random() : null;
        await store.KeepStateAsync(new LinkedInState(Hash(state), command.Keyed ? LinkedInState.Pin : LinkedInState.Reconnect,
            cookie is null ? null : Hash(cookie), tools.Now + LinkedInState.Life), tools.Now, cancellation);
        return new LinkedInStart(LinkedInApi.Authorize(app.ClientId!, app.Callback, state), cookie);
    }

    /// <summary>32 random bytes, base64url.</summary>
    internal static string Random() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>SHA-256 of a value as sent.</summary>
    /// <param name="value">The state or cookie.</param>
    public static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}

/// <summary>LinkedIn's answer at the callback.</summary>
/// <param name="Code">The code, when the member said yes.</param>
/// <param name="State">The state LinkedIn handed back.</param>
/// <param name="Error">LinkedIn's error, when there is one.</param>
/// <param name="Cookie">The pin cookie the browser carried, or null.</param>
public sealed record FinishLinkedInConnectCommand(string? Code, string? State, string? Error, string? Cookie);

/// <summary>Finishes a connect: keeps the token for the right account, or keeps nothing and says why.</summary>
/// <param name="store">Where the connection is kept.</param>
/// <param name="linkedIn">LinkedIn.</param>
/// <param name="tools">The app, the seal, the clock and the status's copy.</param>
public sealed class FinishLinkedInConnectHandler(ILinkedInStore store, ILinkedInClient linkedIn, LinkedInTools tools) : ICommandHandler<FinishLinkedInConnectCommand, string>
{
    /// <summary>The card's address with the result.</summary>
    /// <param name="command">LinkedIn's answer.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<string> HandleAsync(FinishLinkedInConnectCommand command, CancellationToken cancellation)
    {
        string origin = tools.App.Origin;
        string Error(string reason) => LinkedInApi.Return(origin, "error", reason);
        if (!tools.App.SetUp || !await store.ReadyAsync(cancellation))
        {
            return Error(LinkedInReasons.NotSetUp);
        }
        var attempt = string.IsNullOrEmpty(command.State) ? null
            : await store.TakeStateAsync(StartLinkedInConnectHandler.Hash(command.State), tools.Now, cancellation);
        if (attempt is null)
        {
            return Error(LinkedInReasons.State);
        }
        if (command.Error is not null || string.IsNullOrEmpty(command.Code))
        {
            return Error(LinkedInReasons.IsCancel(command.Error) ? LinkedInReasons.Denied : LinkedInReasons.LinkedIn);
        }
        bool pin = attempt.Mode == LinkedInState.Pin;
        if (pin && (command.Cookie is null || attempt.CookieHash is null
            || !CryptographicOperations.FixedTimeEquals(StartLinkedInConnectHandler.Hash(command.Cookie), attempt.CookieHash)))
        {
            return Error(LinkedInReasons.State);
        }
        var token = await linkedIn.TokenAsync(command.Code, tools.App.Callback, cancellation);
        if (!token.Worked)
        {
            return Error(LinkedInReasons.LinkedIn);
        }
        var member = await linkedIn.MemberAsync(token.Value!.AccessToken, cancellation);
        if (!member.Worked)
        {
            return Error(LinkedInReasons.LinkedIn);
        }
        var had = await store.ConnectionAsync(cancellation);
        if (!pin && had is null)
        {
            return Error(LinkedInReasons.FirstConnect);
        }
        if (!pin && had!.OwnerSub != member.Value!.Sub)
        {
            return LinkedInApi.Return(origin, "wrong_account", null);
        }
        var now = tools.Now;
        var (sealedToken, nonce) = tools.Seal.Seal(token.Value.AccessToken);
        bool same = had?.OwnerSub == member.Value!.Sub;
        var kept = new LinkedInConnection(member.Value.Sub, member.Value.Name, sealedToken, nonce, now.AddSeconds(token.Value.ExpiresIn), now,
            string.IsNullOrWhiteSpace(token.Value.Scope) ? LinkedInApi.Scopes : token.Value.Scope,
            same ? had!.DocumentsAllowed : null, same ? had!.CommentRoute : null, now);
        await store.KeepConnectionAsync(kept, cancellation);
        var slot = await linkedIn.InitializeUploadAsync(token.Value.AccessToken, LinkedInApi.Person(kept.OwnerSub), cancellation);
        bool? documents = slot.Worked ? true : slot.Unauthorized || slot.Forbidden ? false : kept.DocumentsAllowed;
        if (documents != kept.DocumentsAllowed)
        {
            await store.KeepConnectionAsync(kept with { DocumentsAllowed = documents }, cancellation);
        }
        tools.Statuses.Drop();
        return LinkedInApi.Return(origin, "ok", null);
    }
}
