using Microsoft.AspNetCore.Authentication.Cookies;

namespace Violet.Api.Auth;

/// <summary>
/// Enforces ADR-006 §Endpoint split: cookie-authenticated principals may hit
/// <c>/api/v1/*</c> and <c>/auth/*</c> only; <c>AgentService</c>-authenticated
/// principals may hit <c>/internal/*</c> only. Cross-traffic is rejected at the
/// middleware layer with 401 so endpoints never see a mismatched scheme.
/// Plan-006 T36.
/// </summary>
/// <remarks>
/// The path-prefix → allowed-schemes map lives in <see cref="AllowList"/> so
/// the rule is reviewable in one place. Anonymous requests are deferred to the
/// authorization pipeline (the fallback policy will 401 them with the right
/// scheme's challenge).
/// </remarks>
public sealed class SchemeScopeMiddleware
{
    /// <summary>
    /// Path-prefix → allowed authentication scheme names. Checked in order;
    /// the first prefix that matches wins. Paths outside the list (e.g.
    /// <c>/healthz</c>, <c>/metrics</c>, <c>/swagger</c>) are unrestricted.
    /// </summary>
    public static readonly IReadOnlyList<(string Prefix, string[] Schemes)> AllowList = new[]
    {
        ("/internal/", new[] { AgentServiceAuthenticationHandler.SchemeName }),
        ("/api/v1/",   new[] { CookieAuthenticationDefaults.AuthenticationScheme }),
        ("/auth/",     new[] { CookieAuthenticationDefaults.AuthenticationScheme }),
    };

    private readonly RequestDelegate _next;

    public SchemeScopeMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        foreach (var (prefix, schemes) in AllowList)
        {
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var authenticatedScheme = ResolveAuthenticatedScheme(context);
            if (authenticatedScheme is null)
            {
                // Anonymous: let the authorization pipeline handle it. The
                // challenge scheme fires off the correct WWW-Authenticate for
                // the path prefix (cookie redirect for /api, AgentService 401
                // for /internal).
                break;
            }
            if (!schemes.Contains(authenticatedScheme, StringComparer.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = schemes[0];
                return;
            }
            break;
        }

        await _next(context).ConfigureAwait(false);
    }

    private static string? ResolveAuthenticatedScheme(HttpContext context)
    {
        var identities = context.User.Identities;
        foreach (var identity in identities)
        {
            if (!identity.IsAuthenticated)
            {
                continue;
            }
            if (!string.IsNullOrEmpty(identity.AuthenticationType))
            {
                return identity.AuthenticationType;
            }
        }
        return null;
    }
}
