using Microsoft.EntityFrameworkCore;
using Violet.Application.Auth;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;

namespace Violet.Infrastructure.Auth;

/// <summary>
/// Default implementation of <see cref="IExternalIdentityResolver"/> backed
/// by <see cref="VioletDbContext"/>. Scoped because it borrows the scoped
/// context's change tracker; callers should invoke it inside an existing
/// request scope (ASP.NET Core wires that up automatically on the OAuth
/// ticket-received path).
/// </summary>
/// <remarks>
/// The resolver intentionally does not call <c>SaveChangesAsync</c> itself —
/// the caller (the OAuth event handler in the API) commits the unit of work.
/// That keeps the provisioning flow testable in isolation and lets a single
/// request scope aggregate the link + cookie sign-in under one transaction.
///
/// Queries explicitly call <c>IgnoreQueryFilters()</c> on <c>Users</c>
/// lookups because the global filter (ADR-005) would otherwise hide every
/// user — and we haven't yet established a current-user scope; this callsite
/// is part of the plan-006 whitelist that plan-006 Phase 4 formalises.
/// </remarks>
public sealed class ExternalIdentityResolver : IExternalIdentityResolver
{
    private readonly VioletDbContext _db;

    public ExternalIdentityResolver(VioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<User> ResolveOrCreateAsync(
        ExternalIdentityDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (string.IsNullOrWhiteSpace(descriptor.Provider))
        {
            throw new ArgumentException("Provider is required.", nameof(descriptor));
        }
        if (string.IsNullOrWhiteSpace(descriptor.ProviderUserId))
        {
            throw new ArgumentException("ProviderUserId is required.", nameof(descriptor));
        }

        var provider = descriptor.Provider.ToLowerInvariant();
        var providerUserId = descriptor.ProviderUserId;

        // Step 1: lookup by (Provider, ProviderUserId).
        var linkedUser = await _db.Users
            .IgnoreQueryFilters()
            .Include(u => u.ExternalIdentities)
            .Where(u => u.ExternalIdentities.Any(
                e => e.Provider == provider && e.ProviderUserId == providerUserId))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (linkedUser is not null)
        {
            // Refresh EmailAtProvider on every successful login so audit
            // trails reflect the latest provider-side value.
            var identity = linkedUser.ExternalIdentities
                .Single(e => e.Provider == provider && e.ProviderUserId == providerUserId);
            SyncEmailAtProvider(identity, descriptor.Email);
            return linkedUser;
        }

        // Step 2: email match when the provider verified the address.
        if (descriptor.EmailVerified && !string.IsNullOrWhiteSpace(descriptor.Email))
        {
            var email = descriptor.Email;
            var candidate = await _db.Users
                .IgnoreQueryFilters()
                .Include(u => u.ExternalIdentities)
                .SingleOrDefaultAsync(u => u.Email == email, cancellationToken)
                .ConfigureAwait(false);

            if (candidate is not null)
            {
                candidate.AddExternalIdentity(provider, providerUserId, descriptor.Email);
                return candidate;
            }
        }

        // Step 3: create a new user + identity.
        var displayName = string.IsNullOrWhiteSpace(descriptor.DisplayName)
            ? descriptor.Email ?? providerUserId
            : descriptor.DisplayName;
        var email2 = string.IsNullOrWhiteSpace(descriptor.Email) ? providerUserId : descriptor.Email;

        var user = User.Create(displayName, email2, descriptor.IanaTimeZone ?? string.Empty);
        user.AddExternalIdentity(provider, providerUserId, descriptor.Email ?? string.Empty);

        _db.Users.Add(user);
        return user;
    }

    private static void SyncEmailAtProvider(ExternalIdentity identity, string email)
    {
        if (string.IsNullOrEmpty(email) || identity.EmailAtProvider == email)
        {
            return;
        }
        identity.UpdateEmailAtProvider(email);
    }
}
