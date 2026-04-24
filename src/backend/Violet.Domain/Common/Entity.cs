namespace Violet.Domain.Common;

/// <summary>
/// Base class for every aggregate root per ADR-005. Carries a server-assigned
/// UUIDv7 identifier plus UTC audit timestamps. Subclasses must funnel state
/// transitions through domain methods; the base protects the auditable fields
/// from arbitrary mutation.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Id"/> is assigned by the persistence layer's save-changes
/// interceptor (via the registered <c>IGuidGenerator</c>) if it is still
/// <see cref="Guid.Empty"/> when the aggregate reaches <c>SaveChangesAsync</c>.
/// Domain factories may also assign it up front by calling the injected
/// generator; in that case the interceptor leaves the existing value alone.
/// </para>
/// <para>
/// <see cref="CreatedAt"/> and <see cref="UpdatedAt"/> are stamped by
/// <c>AuditFieldInterceptor</c> on every <c>SaveChangesAsync</c> — never
/// written by domain code directly.
/// </para>
/// </remarks>
public abstract class Entity
{
    /// <summary>Stable identifier for the aggregate (UUIDv7, server-assigned).</summary>
    public Guid Id { get; protected set; }

    /// <summary>UTC instant the aggregate was first persisted.</summary>
    public DateTime CreatedAt { get; protected set; }

    /// <summary>UTC instant the aggregate was last mutated.</summary>
    public DateTime UpdatedAt { get; protected set; }

    protected Entity()
    {
    }
}
