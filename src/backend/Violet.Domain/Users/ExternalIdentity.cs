namespace Violet.Domain.Users;

/// <summary>
/// Child entity of <see cref="User"/>. One row per linked OAuth provider.
/// Uniqueness on <c>(Provider, ProviderUserId)</c> is enforced by a database
/// index (ADR-005 §Indexes).
/// </summary>
public sealed class ExternalIdentity
{
    private ExternalIdentity()
    {
    }

    private ExternalIdentity(string provider, string providerUserId, string emailAtProvider)
    {
        Provider = provider;
        ProviderUserId = providerUserId;
        EmailAtProvider = emailAtProvider;
    }

    /// <summary>Identity row primary key. Shadow-managed by EF Core but exposed for tests.</summary>
    public Guid Id { get; private set; }

    /// <summary>FK to the owning <see cref="User.Id"/>.</summary>
    public Guid UserId { get; private set; }

    /// <summary>OAuth provider key (e.g. <c>google</c>, <c>microsoft</c>).</summary>
    public string Provider { get; private set; } = string.Empty;

    /// <summary>Provider-assigned user identifier (<c>sub</c> claim for OIDC).</summary>
    public string ProviderUserId { get; private set; } = string.Empty;

    /// <summary>The email the provider reported at link time.</summary>
    public string EmailAtProvider { get; private set; } = string.Empty;

    /// <summary>
    /// Refreshes <see cref="EmailAtProvider"/> on subsequent logins so the
    /// audit trail reflects the latest provider-side email. ADR-006
    /// §User provisioning: "<c>ExternalIdentity.EmailAtProvider</c> is
    /// stored for audit".
    /// </summary>
    public void UpdateEmailAtProvider(string emailAtProvider)
    {
        EmailAtProvider = emailAtProvider ?? string.Empty;
    }

    internal static ExternalIdentity Create(string provider, string providerUserId, string emailAtProvider)
        => new(provider, providerUserId, emailAtProvider);
}
