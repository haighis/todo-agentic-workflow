using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Violet.Api.Auth.Options;

namespace Violet.Api.Auth;

/// <summary>
/// When <see cref="AuthOptions.Enabled"/> is false in Development, the browser
/// still needs a real <c>.AspNetCore.Cookies</c> for the Python agent, which
/// calls <c>GET /api/v1/auth/whoami</c> with a forwarded <c>Cookie</c> header
/// (see ADR-006; <c>ResolveUser</c> in the agent). Assigning
/// <see cref="System.Security.Claims.ClaimsPrincipal"/> in middleware alone
/// does not <c>Set-Cookie</c>, so we <see cref="HttpContextExtensions.SignInAsync"/>
/// the dev user once, then let normal cookie auth handle subsequent requests.
/// </summary>
/// <remarks>
/// Must not touch <c>/internal/*</c>: the Python sidecar calls those paths with
/// <c>Authorization: Bearer</c> only (no cookie). The default authenticate scheme
/// is Cookie, so the request otherwise looks anonymous and this middleware would
/// <see cref="HttpContextExtensions.SignInAsync"/> the dev cookie — then
/// <see cref="SchemeScopeMiddleware"/> rejects Cookie principals on
/// <c>/internal</c> with 401 before AgentService auth runs.
/// </remarks>
public sealed class DevelopmentAuthenticationMiddleware
{
    private readonly RequestDelegate _next;

    public DevelopmentAuthenticationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        IOptionsMonitor<AuthOptions> authOptions,
        IHostEnvironment environment)
    {
        var opts = authOptions.CurrentValue;
        if (environment.IsDevelopment()
            && !opts.Enabled)
        {
            // Agent sidecar → /internal/* uses Bearer + X-Acting-User-Id only.
            if (context.Request.Path.StartsWithSegments("/internal", StringComparison.OrdinalIgnoreCase))
            {
                await _next(context).ConfigureAwait(false);
                return;
            }

            if (context.User?.Identity is { IsAuthenticated: true })
            {
                // Cookie (or other scheme) is already in effect — e.g. after
                // SignIn on a prior request or a prior OAuth test run.
            }
            else
            {
                var userId =
                    opts.DevelopmentUserId is { } configured && configured != Guid.Empty
                        ? configured
                        : AuthOptions.DefaultDevelopmentUserId;

                var claims = new List<Claim>
                {
                    new(ClaimTypes.NameIdentifier, userId.ToString()),
                    new(CurrentUserAccessor.IanaTimeZoneClaimType, "UTC"),
                    new(ClaimTypes.Name, "Local Dev"),
                    new(ClaimTypes.Email, "dev@localhost"),
                };
                var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var principal = new ClaimsPrincipal(identity);
                await context
                    .SignInAsync(
                        CookieAuthenticationDefaults.AuthenticationScheme,
                        principal,
                        new AuthenticationProperties { IsPersistent = true, AllowRefresh = true })
                    .ConfigureAwait(false);
            }
        }

        await _next(context).ConfigureAwait(false);
    }
}
