namespace Violet.Application.Auth;

/// <summary>
/// Raw OAuth callback payload handed to <see cref="IExternalIdentityResolver"/>:
/// everything the resolve-or-link-or-create flow needs to identify (or
/// provision) the linked <c>User</c>. ADR-006 §User provisioning.
/// </summary>
/// <param name="Provider">
/// Provider key — e.g. <c>auth0</c> from the ASP.NET Core scheme name. Case-insensitive but
/// persisted lower-cased so <c>(Provider, ProviderUserId)</c> lookups are
/// deterministic.
/// </param>
/// <param name="ProviderUserId">
/// OIDC <c>sub</c> (or provider-specific subject). Persisted as the
/// <c>ProviderUserId</c> on <c>ExternalIdentity</c>.
/// </param>
/// <param name="Email">
/// Email from the provider. May be empty if the user's provider profile
/// has no public email — resolver returns null in that case.
/// </param>
/// <param name="EmailVerified">
/// Whether the provider asserts the email has been verified. Step 2 of
/// the resolver (fall back to email match) is gated on this.
/// </param>
/// <param name="DisplayName">
/// Human-readable display name ("Ada Lovelace"). Used only when creating
/// a brand-new <c>User</c>.
/// </param>
/// <param name="IanaTimeZone">
/// Provider-supplied time zone, or empty string if none (most providers
/// don't supply one). Captured later via <c>/auth/complete-profile</c>.
/// </param>
public sealed record ExternalIdentityDescriptor(
    string Provider,
    string ProviderUserId,
    string Email,
    bool EmailVerified,
    string DisplayName,
    string IanaTimeZone);
