using Hangfire.Dashboard;
using Microsoft.Extensions.Hosting;

namespace Violet.Api.Hangfire;

/// <summary>
/// <see cref="IDashboardAuthorizationFilter"/> gating the Hangfire dashboard
/// mounted at <c>/admin/hangfire</c>. Plan-002 T35.
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item>Development / Test — always allows access (the dashboard is the
///         main triage tool during local debugging, and the Test env never
///         actually serves it).</item>
///   <item>Every other environment — requires the authenticated principal to
///         carry the <c>system=true</c> claim, mirroring the
///         <c>RequireSystem</c> policy. Anonymous callers are rejected.</item>
/// </list>
/// This is the only permitted reader of that claim in the Sprint-5 surface;
/// the claim is emitted nowhere yet, so effectively production is locked
/// down until an operator seeds a "system" identity by hand — matching the
/// ADR's "no public dashboard" stance.
/// </remarks>
public sealed class HangfireDashboardAuthFilter : IDashboardAuthorizationFilter
{
    /// <summary>Claim type that signals the caller is an operator.</summary>
    public const string SystemClaimType = "system";

    private readonly IHostEnvironment _environment;

    public HangfireDashboardAuthFilter(IHostEnvironment environment)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public bool Authorize(DashboardContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }
        var httpContext = context.GetHttpContext();
        return IsAuthorized(_environment, httpContext);
    }

    /// <summary>
    /// Pure-logic entry point that the xUnit test exercises directly.
    /// Extracted so the test does not have to construct Hangfire's internal
    /// <see cref="DashboardContext"/> subclasses (which differ between
    /// package versions). The <see cref="Authorize"/> override above is a
    /// thin adapter over this method.
    /// </summary>
    public static bool IsAuthorized(IHostEnvironment environment, HttpContext httpContext)
    {
        if (environment is null)
        {
            throw new ArgumentNullException(nameof(environment));
        }
        if (httpContext is null)
        {
            throw new ArgumentNullException(nameof(httpContext));
        }
        if (environment.IsDevelopment() || environment.IsEnvironment("Test"))
        {
            return true;
        }
        var principal = httpContext.User;
        if (principal?.Identity is null || !principal.Identity.IsAuthenticated)
        {
            return false;
        }
        return principal.HasClaim(c => c.Type == SystemClaimType && c.Value == "true");
    }
}
