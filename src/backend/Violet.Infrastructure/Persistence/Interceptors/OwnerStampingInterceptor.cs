using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;

namespace Violet.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Stamps and validates <c>OwnerId</c> on every <see cref="IOwnedByUser"/>
/// aggregate reaching <c>SaveChangesAsync</c> with <see cref="EntityState.Added"/>.
/// Plan-006 T21 / ADR-006 §Ownership stamping.
///
/// <list type="bullet">
///   <item>Empty <c>OwnerId</c> is populated from <see cref="ICurrentUser.Id"/>.</item>
///   <item>Non-empty <c>OwnerId</c> that disagrees with the current user throws —
///         this is a programmer error, not a security check.</item>
///   <item>The interceptor refuses to run if no user is bound to the scope
///         (<see cref="ICurrentUser.IsAuthenticated"/> is false) — callers that
///         legitimately need owner-stamping-free inserts (migrator seed,
///         maintenance jobs) use <see cref="SystemScope"/>.</item>
/// </list>
/// </summary>
/// <remarks>
/// A separate interceptor from <c>AuditFieldInterceptor</c> keeps the two
/// concerns testable in isolation: audit stamping is universal; owner stamping
/// is specific to the user-scoped aggregates that opt in via <c>IOwnedByUser</c>.
/// </remarks>
public sealed class OwnerStampingInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUser _currentUser;

    public OwnerStampingInterceptor(ICurrentUser currentUser)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        Guid? currentUserId = null;

        foreach (EntityEntry entry in context.ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Added)
            {
                continue;
            }
            if (entry.Entity is not IOwnedByUser owned)
            {
                continue;
            }

            var ownerProperty = entry.Property(nameof(IOwnedByUser.OwnerId));
            var actualOwner = (Guid)(ownerProperty.CurrentValue ?? Guid.Empty);

            if (actualOwner == Guid.Empty)
            {
                // Resolve lazily so unrelated inserts (e.g. User rows) do not
                // force a principal-lookup they don't need.
                currentUserId ??= RequireCurrentUserId();
                ownerProperty.CurrentValue = currentUserId.Value;
                continue;
            }

            currentUserId ??= RequireCurrentUserId();
            if (actualOwner != currentUserId.Value)
            {
                throw new InvalidOperationException(
                    $"OwnerId stamp mismatch: programmer error. Expected {currentUserId.Value}, got {actualOwner}.");
            }
        }
    }

    private Guid RequireCurrentUserId()
    {
        if (!_currentUser.IsAuthenticated)
        {
            throw new InvalidOperationException(
                "Cannot stamp OwnerId: no authenticated user is bound to this scope. "
                + "Inserts of IOwnedByUser aggregates must happen inside an authenticated "
                + "request or an IUserImpersonationScope.Impersonate(...) block. "
                + "Maintenance / seed paths should use SystemScope.CreateSystemScope().");
        }
        return _currentUser.Id;
    }
}
