namespace Violet.Application.Abstractions;

/// <summary>
/// The authenticated caller's identity, scoped per request. Populated from
/// <c>HttpContext.User</c> claims by the API composition root; injected into
/// handlers and any code that needs the caller's id or time zone. ADR-006
/// §<c>ICurrentUser</c> service.
/// </summary>
/// <remarks>
/// Distinct from <see cref="Violet.Domain.Abstractions.ICurrentUserAccessor"/>
/// which hands back a nullable <c>Guid?</c> to the EF Core query filter. A
/// single accessor implementation satisfies both contracts: <see cref="Id"/>
/// throws when unauthenticated (caller bugs surface loudly) while
/// <c>ICurrentUserAccessor.UserId</c> returns <c>null</c> (the query filter
/// hides every row safely).
/// </remarks>
public interface ICurrentUser
{
    /// <summary>
    /// The authenticated user's id. Throws
    /// <see cref="InvalidOperationException"/> when no user is bound to the
    /// current scope (e.g. anonymous request, background job without an
    /// active impersonation scope).
    /// </summary>
    Guid Id { get; }

    /// <summary>True when a user principal is resolved for this scope.</summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// IANA time zone id from the principal's <c>iana_tz</c> claim. Empty
    /// string when the user has not yet completed time-zone capture
    /// (<c>/auth/complete-profile</c>).
    /// </summary>
    string IanaTimeZone { get; }
}
