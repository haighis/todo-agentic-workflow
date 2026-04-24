using Violet.Domain.Common;

namespace Violet.Domain.Users;

/// <summary>
/// The tenant unit. Created on first OAuth login (ADR-006). Carries the
/// display name, email, and IANA timezone used to resolve due dates and
/// quiet hours. <see cref="User"/> is the only aggregate root without an
/// <c>OwnerId</c> — it is the owner.
/// </summary>
public sealed class User : Entity
{
    private readonly List<ExternalIdentity> _externalIdentities = new();

    /// <summary>EF Core / serializer constructor.</summary>
    private User()
    {
    }

    private User(string displayName, string email, string ianaTimeZone)
    {
        DisplayName = displayName;
        Email = email;
        IanaTimeZone = ianaTimeZone;
    }

    public string DisplayName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    /// <summary>IANA timezone identifier (e.g. <c>Europe/London</c>).</summary>
    public string IanaTimeZone { get; private set; } = string.Empty;

    /// <summary>External OAuth identities linked to this user.</summary>
    public IReadOnlyCollection<ExternalIdentity> ExternalIdentities => _externalIdentities.AsReadOnly();

    /// <summary>
    /// Factory — produces a new user with the given profile. <paramref name="ianaTimeZone"/>
    /// may be empty when the provider did not supply one; the first-login
    /// capture flow (ADR-006 §User provisioning) populates it via
    /// <see cref="SetTimeZone"/> before any due-date calculation runs.
    /// </summary>
    public static User Create(string displayName, string email, string ianaTimeZone)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("Display name is required.", nameof(displayName));
        }
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Email is required.", nameof(email));
        }

        return new User(displayName, email, ianaTimeZone ?? string.Empty);
    }

    /// <summary>
    /// Creates a user with a caller-chosen id — used only when authentication
    /// is bypassed for local development so the principal's NameIdentifier can
    /// match a seeded row.
    /// </summary>
    public static User CreateWithFixedId(Guid id, string displayName, string email, string ianaTimeZone)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("User id cannot be empty.", nameof(id));
        }

        var user = Create(displayName, email, ianaTimeZone);
        user.Id = id;
        return user;
    }

    /// <summary>
    /// Sets (or updates) the IANA time zone id on this user. Used by the
    /// first-login time-zone capture flow in ADR-006; a newly provisioned
    /// user starts with an empty zone and must complete the profile before
    /// due-date semantics can be resolved.
    /// </summary>
    public void SetTimeZone(string ianaTimeZone)
    {
        if (string.IsNullOrWhiteSpace(ianaTimeZone))
        {
            throw new ArgumentException("IANA timezone is required.", nameof(ianaTimeZone));
        }

        IanaTimeZone = ianaTimeZone;
    }

    /// <summary>Updates the mutable profile fields.</summary>
    public void UpdateProfile(string displayName, string email, string ianaTimeZone)
    {
        if (string.IsNullOrWhiteSpace(displayName))
        {
            throw new ArgumentException("Display name is required.", nameof(displayName));
        }
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Email is required.", nameof(email));
        }
        if (string.IsNullOrWhiteSpace(ianaTimeZone))
        {
            throw new ArgumentException("IANA timezone is required.", nameof(ianaTimeZone));
        }

        DisplayName = displayName;
        Email = email;
        IanaTimeZone = ianaTimeZone;
    }

    /// <summary>Links a new external identity. Throws if the provider pair is already present.</summary>
    public ExternalIdentity AddExternalIdentity(string provider, string providerUserId, string emailAtProvider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new ArgumentException("Provider is required.", nameof(provider));
        }
        if (string.IsNullOrWhiteSpace(providerUserId))
        {
            throw new ArgumentException("ProviderUserId is required.", nameof(providerUserId));
        }

        if (_externalIdentities.Any(e =>
            e.Provider == provider && e.ProviderUserId == providerUserId))
        {
            throw new InvalidOperationException(
                $"External identity already exists for provider '{provider}'.");
        }

        var identity = ExternalIdentity.Create(provider, providerUserId, emailAtProvider);
        _externalIdentities.Add(identity);
        return identity;
    }

    /// <summary>Removes a linked external identity. No-op if it isn't attached.</summary>
    public void RemoveExternalIdentity(string provider, string providerUserId)
    {
        var match = _externalIdentities.FirstOrDefault(e =>
            e.Provider == provider && e.ProviderUserId == providerUserId);
        if (match is not null)
        {
            _externalIdentities.Remove(match);
        }
    }
}
