using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Violet.Api.Endpoints;

/// <summary>
/// Operational routes — health, readiness, metrics, Swagger UI — registered
/// outside the auth policy and rate limiter. Plan-007 T18.
/// </summary>
/// <remarks>
/// Sprint 0 already mapped <c>/healthz</c>, <c>/readyz</c>, and <c>/metrics</c>
/// via <c>MapHealthChecks</c> / <c>MapMetrics</c> in <c>Program.cs</c>. This
/// method adds the ADR-007-canonical aliases <c>/health</c> and
/// <c>/health/ready</c> so the ADR-documented paths work as well. The
/// aliases redirect rather than duplicate the health-check pipeline so
/// response bodies stay identical across the two names.
/// </remarks>
public static class OperationalEndpoints
{
    public static IEndpointRouteBuilder MapOperationalEndpoints(this IEndpointRouteBuilder app)
    {
        // Canonical ADR names — permanent redirects to the Sprint-0 routes so
        // we don't double-register the health pipeline. Anonymous, excluded
        // from rate limiter + OpenAPI.
        app.MapGet("/health", () => Results.Redirect("/healthz", permanent: true))
            .AllowAnonymous()
            .ExcludeFromDescription()
            .DisableRateLimiting();

        app.MapGet("/health/ready", () => Results.Redirect("/readyz", permanent: true))
            .AllowAnonymous()
            .ExcludeFromDescription()
            .DisableRateLimiting();

        return app;
    }
}
