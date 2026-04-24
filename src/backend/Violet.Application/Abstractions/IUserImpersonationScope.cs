namespace Violet.Application.Abstractions;

/// <summary>
/// Background-job seam. Wrap a unit of work in
/// <c>using (_scope.Impersonate(userId)) { … }</c> and the ambient
/// <see cref="ICurrentUser"/>/<c>ICurrentUserAccessor</c> will report
/// <paramref name="ownerId"/> for the duration — so EF Core's global query
/// filter and ownership stamping behave as if the user had made the request.
/// ADR-006 §<c>ICurrentUser</c> service.
/// </summary>
public interface IUserImpersonationScope
{
    /// <summary>
    /// Pushes <paramref name="ownerId"/> onto the ambient impersonation
    /// stack; the returned token pops it on <see cref="IDisposable.Dispose"/>.
    /// Nested calls are supported and unwind in LIFO order.
    /// </summary>
    IDisposable Impersonate(Guid ownerId);
}

/// <summary>
/// Hook consumed by the <c>CurrentUserAccessor</c> implementation to read
/// the current impersonation frame when no <c>HttpContext</c> is available.
/// Separate from <see cref="IUserImpersonationScope"/> so the accessor can
/// depend on a read-only surface while the scope itself is the only writer.
/// </summary>
public interface IUserImpersonationContext
{
    /// <summary>The topmost impersonated user id in this async flow, or <c>null</c>.</summary>
    Guid? CurrentOwnerId { get; }
}

/// <summary>
/// Marks a background-job principal. Populated by the job-runner shim later
/// in plan-006 / plan-002; Sprint 2 ships the empty placeholder so DI
/// consumers can depend on it without waiting for the implementation.
/// </summary>
public interface ISystemContext
{
    /// <summary>Non-user caller tag for audit logs.</summary>
    string SystemCallerName { get; }
}
