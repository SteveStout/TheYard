// What LinkedIn posting's handlers are handed beside their ports (ADR: LinkedIn posting through the self-serve API):
// the app's two values and the site's canonical origin, the seal the token is kept under, the clock, the status's
// half-minute copy, and the pause between document polls. One record, so no handler takes six things.
using System.Security.Cryptography;
using System.Text;

namespace TheYard.Application.Features.Blog;

/// <summary>The LinkedIn app as configured, and where the site is.</summary>
/// <param name="ClientId">LinkedIn__ClientId; unset, empty or starting with two underscores reads as not set up.</param>
/// <param name="ClientSecret">LinkedIn__ClientSecret, by the same rule.</param>
/// <param name="Origin">The canonical origin every address LinkedIn or a calendar sees is built from; empty in a test.</param>
public sealed record LinkedInApp(string? ClientId, string? ClientSecret, string Origin)
{
    /// <summary>True when both values are set (the operator's key's rule: a value starting with two underscores is a placeholder).</summary>
    public bool SetUp => Usable(ClientId) && Usable(ClientSecret);

    /// <summary>The callback, exactly as the authorize address and the token call carry it.</summary>
    public string Callback => Origin + Domain.Features.Blog.LinkedInApi.CallbackPath;

    /// <summary>The public reconnect link.</summary>
    public string Reconnect => Origin + Domain.Features.Blog.LinkedInApi.ReconnectPath;

    /// <summary>The day-50 calendar file.</summary>
    public string Reminder => Origin + Domain.Features.Blog.LinkedInApi.ReminderPath;

    /// <summary>Whether a configured value is a real one.</summary>
    /// <param name="value">The value.</param>
    public static bool Usable(string? value) => !string.IsNullOrWhiteSpace(value) && !value.StartsWith("__", StringComparison.Ordinal);
}

/// <summary>
/// The token's seal: AES-GCM with a fresh 12-byte nonce every time, under a key that is HKDF-SHA256 over the session
/// signing key with its own info string, so the token never needs a secret of its own. A changed signing key opens
/// nothing, which reads as lapsed: one reconnect.
/// </summary>
public sealed class LinkedInTokenSeal
{
    private readonly byte[] _key;

    /// <summary>The seal for one signing key.</summary>
    /// <param name="signingKey">Auth:SigningKey, or the key the process invented when none is configured.</param>
    public LinkedInTokenSeal(string signingKey) =>
        _key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(signingKey), 32, [], Encoding.UTF8.GetBytes("theyard.linkedin.token.v1"));

    /// <summary>The token sealed: the cipher text with its tag, and the nonce.</summary>
    /// <param name="token">The token.</param>
    public (byte[] Sealed, byte[] Nonce) Seal(string token)
    {
        byte[] nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        byte[] plain = Encoding.UTF8.GetBytes(token);
        byte[] cipher = new byte[plain.Length + AesGcm.TagByteSizes.MaxSize];
        using var aes = new AesGcm(_key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plain, cipher.AsSpan(0, plain.Length), cipher.AsSpan(plain.Length));
        return (cipher, nonce);
    }

    /// <summary>The token, or null when the row will not open: no token kept, or a different signing key.</summary>
    /// <param name="sealedToken">The cipher text with its tag.</param>
    /// <param name="nonce">The nonce it was sealed with.</param>
    public string? Open(byte[]? sealedToken, byte[]? nonce)
    {
        int tag = AesGcm.TagByteSizes.MaxSize;
        if (sealedToken is null || nonce is not { Length: 12 } || sealedToken.Length < tag)
        {
            return null;
        }
        try
        {
            byte[] plain = new byte[sealedToken.Length - tag];
            using var aes = new AesGcm(_key, tag);
            aes.Decrypt(nonce, sealedToken.AsSpan(0, plain.Length), sealedToken.AsSpan(plain.Length), plain);
            return Encoding.UTF8.GetString(plain);
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }
}

/// <summary>The status's half-minute copy, dropped on every connect and every publish.</summary>
public sealed class LinkedInStatusCache
{
    private readonly Lock _gate = new();
    private (LinkedInStatus Status, DateTimeOffset At)? _kept;

    /// <summary>The kept status when it is under 30 seconds old.</summary>
    /// <param name="now">The instant asked about.</param>
    public LinkedInStatus? Fresh(DateTimeOffset now)
    {
        lock (_gate)
        {
            return _kept is { } kept && now - kept.At < TimeSpan.FromSeconds(30) ? kept.Status : null;
        }
    }

    /// <summary>Holds a status made now.</summary>
    /// <param name="status">The status.</param>
    /// <param name="now">When it was made.</param>
    public void Hold(LinkedInStatus status, DateTimeOffset now)
    {
        lock (_gate)
        {
            _kept = (status, now);
        }
    }

    /// <summary>Drops the copy, so the next read is made fresh.</summary>
    public void Drop()
    {
        lock (_gate)
        {
            _kept = null;
        }
    }
}

/// <summary>What every LinkedIn handler is handed beside its ports.</summary>
/// <param name="App">The app's values and the canonical origin.</param>
/// <param name="Seal">The token's seal.</param>
/// <param name="Clock">The clock.</param>
/// <param name="Statuses">The status's half-minute copy.</param>
/// <param name="Pause">Waits between document polls; the suite hands in one that does not wait.</param>
public sealed record LinkedInTools(LinkedInApp App, LinkedInTokenSeal Seal, TimeProvider Clock, LinkedInStatusCache Statuses, Func<TimeSpan, CancellationToken, Task> Pause)
{
    /// <summary>Central time, where every date on the card is read.</summary>
    public static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    /// <summary>The instant now.</summary>
    public DateTimeOffset Now => Clock.GetUtcNow();
}
