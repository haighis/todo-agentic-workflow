namespace Violet.Domain.Abstractions;

/// <summary>
/// Returns the currently authenticated user's identifier. Consumed by the
/// persistence layer's global query filter (ADR-005 §Multi-tenancy seam);
/// populated by ADR-006 at HTTP-request scope. Returns <c>null</c> when no
/// user context is established (e.g. background jobs, startup, tests without
/// a seeded context); the filter then hides every user-scoped row.
/// </summary>
public interface ICurrentUserAccessor
{
    /// <summary>The current user's id, or <c>null</c> if none is set.</summary>
    Guid? UserId { get; }
}
