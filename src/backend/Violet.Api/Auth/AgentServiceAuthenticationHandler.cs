using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Api.Auth.Options;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;

namespace Violet.Api.Auth;

/// <summary>
/// Bearer-token authentication for the Python agent sidecar. Plan-006 T33
/// / ADR-006 §Agent sidecar authentication. Expects two headers:
/// <list type="bullet">
///   <item><c>Authorization: Bearer &lt;token&gt;</c> — compared constant-time
///         against the primary and (optional) rotation tokens.</item>
///   <item><c>X-Acting-User-Id: &lt;guid&gt;</c> — the end-user on whose behalf
///         the sidecar is calling. Loaded via <see cref="VioletDbContext"/>
///         with query filters bypassed; the handler then authenticates the
///         caller as that user.</item>
/// </list>
/// Emits an <c>agent_service</c> claim so audit logs can tell sidecar-signed
/// requests from user-cookie-signed ones, even though both share
/// <c>NameIdentifier</c>. The scheme is named <see cref="SchemeName"/>.
/// </summary>
public sealed class AgentServiceAuthenticationHandler
    : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>Name used to register this handler via <c>AddScheme&lt;&gt;</c>.</summary>
    public const string SchemeName = "AgentService";

    /// <summary>Header carrying the end-user id the sidecar acts for.</summary>
    public const string ActingUserHeader = "X-Acting-User-Id";

    /// <summary>Marker claim so audit code can identify sidecar-authenticated principals.</summary>
    public const string AgentServiceClaimType = "agent_service";

    private readonly IOptionsMonitor<AgentServiceOptions> _serviceOptions;
    private readonly VioletDbContext _db;

    public AgentServiceAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOptionsMonitor<AgentServiceOptions> serviceOptions,
        VioletDbContext db)
        : base(options, logger, encoder)
    {
        _serviceOptions = serviceOptions ?? throw new ArgumentNullException(nameof(serviceOptions));
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authHeader = Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(authHeader))
        {
            return AuthenticateResult.NoResult();
        }
        const string bearerPrefix = "Bearer ";
        if (!authHeader.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        var presented = authHeader[bearerPrefix.Length..].Trim();
        if (presented.Length == 0)
        {
            return AuthenticateResult.Fail("Empty bearer token.");
        }

        var opts = _serviceOptions.CurrentValue;
        if (!TokenMatches(presented, opts.Token) && !TokenMatches(presented, opts.TokenNext))
        {
            return AuthenticateResult.Fail("Bearer token is not recognised.");
        }

        if (!Request.Headers.TryGetValue(ActingUserHeader, out var actingRaw)
            || string.IsNullOrWhiteSpace(actingRaw.ToString()))
        {
            return AuthenticateResult.Fail("Missing or malformed X-Acting-User-Id header");
        }
        if (!Guid.TryParse(actingRaw.ToString(), out var actingUserId))
        {
            return AuthenticateResult.Fail("Missing or malformed X-Acting-User-Id header");
        }

        // Load the user outside any user-scoped query filter — at this point
        // no ICurrentUser exists yet, so the filter would hide every row.
        // This call site is listed in IgnoreQueryFiltersWhitelist (plan-006 T22).
        var user = await _db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == actingUserId, Context.RequestAborted)
            .ConfigureAwait(false);
        if (user is null)
        {
            return AuthenticateResult.Fail($"Acting user {actingUserId} does not exist.");
        }

        var identity = new ClaimsIdentity(SchemeName);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
        identity.AddClaim(new Claim(
            CurrentUserAccessor.IanaTimeZoneClaimType,
            user.IanaTimeZone ?? string.Empty));
        identity.AddClaim(new Claim(AgentServiceClaimType, "true"));
        if (!string.IsNullOrEmpty(user.Email))
        {
            identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
        }
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    private static bool TokenMatches(string presented, string? configured)
    {
        if (string.IsNullOrEmpty(configured))
        {
            return false;
        }
        var a = Encoding.UTF8.GetBytes(presented);
        var b = Encoding.UTF8.GetBytes(configured);
        if (a.Length != b.Length)
        {
            return false;
        }
        return CryptographicOperations.FixedTimeEquals(a, b);
    }

    /// <summary>
    /// Overrides the default challenge response so unauthenticated calls to
    /// internal endpoints surface the correct <c>WWW-Authenticate</c> header
    /// (plan-006 T36 expects the scheme-scope middleware to prompt with
    /// <c>AgentService</c>).
    /// </summary>
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = SchemeName;
        return Task.CompletedTask;
    }
}
