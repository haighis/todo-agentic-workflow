using Violet.Domain.Users;

namespace Violet.Application.Auth;

/// <summary>
/// OAuth callback provisioning seam. Resolves an incoming
/// <see cref="ExternalIdentityDescriptor"/> to an existing <see cref="User"/>
/// (by <c>(Provider, ProviderUserId)</c>), links a new external identity to
/// an existing user (by verified email), or creates a brand-new user, per
/// ADR-006 §User provisioning.
/// </summary>
public interface IExternalIdentityResolver
{
    /// <summary>
    /// Three-step lookup: (1) existing <c>ExternalIdentity</c>,
    /// (2) existing <c>User</c> by verified email + link,
    /// (3) create new <c>User</c> + <c>ExternalIdentity</c>. Persists
    /// <see cref="ExternalIdentity.EmailAtProvider"/> on every path.
    /// </summary>
    Task<User> ResolveOrCreateAsync(
        ExternalIdentityDescriptor descriptor,
        CancellationToken cancellationToken = default);
}
