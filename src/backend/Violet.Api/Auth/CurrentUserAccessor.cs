using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;

namespace Violet.Api.Auth;

/// <summary>
/// Request-scoped accessor that satisfies both <see cref="ICurrentUser"/>
/// (handler-facing, throws on missing identity) and
/// <see cref="ICurrentUserAccessor"/> (EF-filter-facing, nullable).
/// Three-tier lookup per ADR-006:
/// <list type="number">
///   <item><c>HttpContext.User</c> claims when an HTTP request is active.</item>
///   <item>Ambient <see cref="IUserImpersonationContext"/> frame for background jobs.</item>
///   <item>Nothing — <c>UserId</c> is <c>null</c>, <c>Id</c> throws.</item>
/// </list>
/// The IANA time-zone claim name is <c>iana_tz</c>, matching the claim the
/// OAuth <c>OnTicketReceived</c> handler stamps onto the canonical principal.
/// </summary>
public sealed class CurrentUserAccessor : ICurrentUser, ICurrentUserAccessor
{
    /// <summary>Claim type carrying the user's IANA time zone id.</summary>
    public const string IanaTimeZoneClaimType = "iana_tz";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserImpersonationContext _impersonation;

    public CurrentUserAccessor(
        IHttpContextAccessor httpContextAccessor,
        IUserImpersonationContext impersonation)
    {
        _httpContextAccessor = httpContextAccessor
            ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _impersonation = impersonation
            ?? throw new ArgumentNullException(nameof(impersonation));
    }

    /// <inheritdoc />
    Guid? ICurrentUserAccessor.UserId => TryResolveUserId();

    /// <inheritdoc />
    public Guid Id =>
        TryResolveUserId()
        ?? throw new InvalidOperationException(
            "No current user is bound to this scope. Call this only inside an authenticated "
            + "request or a IUserImpersonationScope.Impersonate(...) block.");

    /// <inheritdoc />
    public bool IsAuthenticated => TryResolveUserId().HasValue;

    /// <inheritdoc />
    public string IanaTimeZone
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var tz = user?.FindFirstValue(IanaTimeZoneClaimType);
            return tz ?? string.Empty;
        }
    }

    private Guid? TryResolveUserId()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var raw = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(raw) && Guid.TryParse(raw, out var parsed))
        {
            return parsed;
        }

        return _impersonation.CurrentOwnerId;
    }
}
