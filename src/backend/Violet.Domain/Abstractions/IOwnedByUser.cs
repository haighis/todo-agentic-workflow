namespace Violet.Domain.Abstractions;

/// <summary>
/// Marker contract for aggregate roots that are owned by a <c>User</c>. Read
/// by the persistence layer's <c>OwnerStampingInterceptor</c> on insert to
/// (a) populate <see cref="OwnerId"/> from the current user when it is
/// <see cref="System.Guid.Empty"/> and (b) reject inserts whose
/// <see cref="OwnerId"/> disagrees with the current user — the latter is a
/// programmer error per ADR-006 §Ownership stamping, not a security check.
/// </summary>
/// <remarks>
/// Domain stays EF-free: this interface has no behaviour, only a shape. The
/// interceptor lives in Infrastructure and matches on the interface.
/// <c>User</c> itself is exempt (it has no owner — it is the owner).
/// </remarks>
public interface IOwnedByUser
{
    /// <summary>FK to the owning <c>User</c>.</summary>
    Guid OwnerId { get; }
}
