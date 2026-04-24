using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Conversations;
using Violet.Domain.Goals;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Domain.Todos;
using Violet.Infrastructure.Persistence;

namespace Violet.Api.Auth;

/// <summary>
/// Per-resource ownership check. Used by the <c>"RequireOwner"</c> policy on
/// any <c>/{id}</c> endpoint that operates on a user-scoped aggregate. Plan-006 T25.
/// </summary>
/// <remarks>
/// The requirement is deliberately empty — the handler does all the work and
/// can be registered multiple times (one per resource type). Plan-007 wires
/// per-endpoint requirements when the HTTP surface lands; Sprint 2 ships the
/// handler so <c>CrossUserIsolationTests</c> can exercise it in-process.
/// </remarks>
public sealed class OwnerRequirement : IAuthorizationRequirement
{
}

/// <summary>
/// Generic authorization handler for <see cref="IOwnedByUser"/> aggregates.
/// Loads the supplied resource from <see cref="VioletDbContext"/> by its id,
/// compares <c>OwnerId</c> to <see cref="ICurrentUser.Id"/>, succeeds on match.
/// Dispatches by resource type — each user-scoped aggregate has its own
/// <c>case</c> so the DbSet is known at compile time.
/// </summary>
/// <remarks>
/// TODO(plan-007): per-endpoint authorization requirements may refine this —
/// e.g. <c>TodoItem</c> might need a list-scoped variant that joins through
/// <c>TodoList</c>. The current design is deliberately coarse so the
/// cross-user isolation invariant ships in Sprint 2.
/// </remarks>
public sealed class OwnerAuthorizationHandler
    : AuthorizationHandler<OwnerRequirement, IOwnedByUser>
{
    private readonly ICurrentUser _currentUser;

    public OwnerAuthorizationHandler(ICurrentUser currentUser)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        OwnerRequirement requirement,
        IOwnedByUser resource)
    {
        if (!_currentUser.IsAuthenticated)
        {
            context.Fail();
            return Task.CompletedTask;
        }
        if (resource.OwnerId == _currentUser.Id)
        {
            context.Succeed(requirement);
        }
        else
        {
            context.Fail();
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// Route-value-based ownership dispatcher. Given a resource id and an entity
/// type token, loads the entity through <see cref="VioletDbContext"/> (with
/// query filters bypassed — the whole point of this check is to authorise a
/// cross-tenant lookup) and runs the handler. Plan-007 will wire this onto
/// the HTTP pipeline once endpoints exist; Sprint 2 exposes it as a plain
/// service so <c>CrossUserIsolationTests</c> can drive it in-process.
/// </summary>
public sealed class OwnerLookup
{
    private readonly VioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public OwnerLookup(VioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    /// <summary>
    /// Returns <c>true</c> when the current user owns the resource of type
    /// <paramref name="resourceType"/> with id <paramref name="resourceId"/>,
    /// <c>false</c> if the resource doesn't exist or is owned by someone else.
    /// Smoke-level; the Phase 7 endpoints layer may refine per-resource.
    /// </summary>
    public async Task<bool> IsOwnerAsync(
        Type resourceType,
        Guid resourceId,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated)
        {
            return false;
        }

        // TODO(plan-007): move per-aggregate dispatch to a dictionary that
        // endpoints register on their own. Start small.
        IOwnedByUser? entity = resourceType switch
        {
            _ when resourceType == typeof(TodoList) =>
                await LoadAsync<TodoList>(_db.TodoLists, resourceId, cancellationToken).ConfigureAwait(false),
            _ when resourceType == typeof(TodoItem) =>
                await LoadAsync<TodoItem>(_db.TodoItems, resourceId, cancellationToken).ConfigureAwait(false),
            _ when resourceType == typeof(Goal) =>
                await LoadAsync<Goal>(_db.Goals, resourceId, cancellationToken).ConfigureAwait(false),
            _ when resourceType == typeof(Conversation) =>
                await LoadAsync<Conversation>(_db.Conversations, resourceId, cancellationToken).ConfigureAwait(false),
            _ when resourceType == typeof(NotificationPreference) =>
                await LoadAsync<NotificationPreference>(_db.NotificationPreferences, resourceId, cancellationToken).ConfigureAwait(false),
            _ when resourceType == typeof(ScheduledJob) =>
                await LoadAsync<ScheduledJob>(_db.ScheduledJobs, resourceId, cancellationToken).ConfigureAwait(false),
            _ => throw new ArgumentException(
                $"No owner-authorization dispatch registered for {resourceType.FullName}. "
                + "Extend OwnerLookup or register a bespoke handler (TODO(plan-007)).",
                nameof(resourceType)),
        };

        if (entity is null)
        {
            return false;
        }
        return entity.OwnerId == _currentUser.Id;
    }

    private static async Task<T?> LoadAsync<T>(
        DbSet<T> set,
        Guid id,
        CancellationToken cancellationToken)
        where T : class
    {
        // No IgnoreQueryFilters — the global filter is the first line of
        // defence. If the filter hides the row, the resource is "not found"
        // from this user's perspective and the handler fails authorization.
        // The ownership check below is belt-and-braces for the future
        // plan-007 endpoint variants that deliberately bypass the filter
        // (e.g. admin / cross-tenant flows we haven't designed yet).
        return await set
            .AsNoTracking()
            .FirstOrDefaultAsync(e => EF.Property<Guid>(e, "Id") == id, cancellationToken)
            .ConfigureAwait(false);
    }
}
