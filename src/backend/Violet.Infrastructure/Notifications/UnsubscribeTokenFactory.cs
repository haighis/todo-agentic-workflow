using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Issues + validates the signed tokens placed in email footers and the
/// SendGrid <c>List-Unsubscribe</c> header. Plan-002 T31.
/// </summary>
/// <remarks>
/// <para>
/// Wraps ASP.NET Core Data Protection with the static purpose
/// <c>"violet.notifications.unsubscribe.v1"</c> (per the ADR — bumping the
/// suffix is how we'd rotate the token shape without invalidating the keyring
/// itself). The token payload is a tiny JSON document carrying user id,
/// channel, and an issued-at timestamp; the data-protector layers
/// authenticated encryption around it. Expiry is enforced explicitly so
/// validation can return a meaningful failure reason rather than the
/// generic "the protected payload is invalid".
/// </para>
/// <para>
/// Tokens are URL-safe base64 (the standard data-protector output) so they
/// can be dropped into a query-string parameter without escaping.
/// </para>
/// </remarks>
public sealed class UnsubscribeTokenFactory
{
    /// <summary>Data-protection purpose string. Bump the suffix to retire all outstanding tokens.</summary>
    public const string Purpose = "violet.notifications.unsubscribe.v1";

    /// <summary>Default issuance window. The ADR caps this at 90 days.</summary>
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(90);

    private readonly IDataProtector _protector;
    private readonly IClock _clock;

    public UnsubscribeTokenFactory(IDataProtectionProvider provider, IClock clock)
    {
        if (provider is null) { throw new ArgumentNullException(nameof(provider)); }
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _protector = provider.CreateProtector(Purpose);
    }

    /// <summary>Issues a token that expires after <see cref="DefaultLifetime"/>.</summary>
    public string Issue(Guid userId, Channel channel)
        => Issue(userId, channel, DefaultLifetime);

    /// <summary>Issues a token with an explicit lifetime (used by tests for expiry assertions).</summary>
    public string Issue(Guid userId, Channel channel, TimeSpan lifetime)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User id is required.", nameof(userId));
        }
        if (lifetime <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Lifetime must be positive.");
        }
        var now = _clock.UtcNow;
        var payload = new TokenPayload(
            UserId: userId,
            Channel: (int)channel,
            IssuedAtUnix: ToUnixSeconds(now),
            ExpiresAtUnix: ToUnixSeconds(now.Add(lifetime)));
        var json = JsonSerializer.SerializeToUtf8Bytes(payload);
        return _protector.Protect(Convert.ToBase64String(json));
    }

    /// <summary>
    /// Validates the supplied token. Returns true only when the data-protector
    /// accepts the envelope, the JSON deserialises, and the expiry has not
    /// passed.
    /// </summary>
    public bool TryValidate(string token, out Guid userId, out Channel channel)
    {
        userId = Guid.Empty;
        channel = Channel.None;
        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        string base64;
        try
        {
            base64 = _protector.Unprotect(token);
        }
        catch (Exception)
        {
            // Tampered / wrong-purpose / wrong-key — uniformly reject.
            return false;
        }

        TokenPayload? payload;
        try
        {
            var bytes = Convert.FromBase64String(base64);
            payload = JsonSerializer.Deserialize<TokenPayload>(bytes);
        }
        catch (Exception)
        {
            return false;
        }
        if (payload is null)
        {
            return false;
        }

        var nowUnix = ToUnixSeconds(_clock.UtcNow);
        if (payload.ExpiresAtUnix <= nowUnix)
        {
            return false;
        }

        userId = payload.UserId;
        channel = (Channel)payload.Channel;
        return true;
    }

    private static long ToUnixSeconds(DateTime utc)
        => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeSeconds();

    private sealed record TokenPayload(Guid UserId, int Channel, long IssuedAtUnix, long ExpiresAtUnix);
}
