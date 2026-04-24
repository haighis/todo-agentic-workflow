using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Violet.Api.Endpoints.Filters;

namespace Violet.Api.Endpoints;

/// <summary>
/// Shared endpoint-group builders. Plan-007 T15.
/// </summary>
/// <remarks>
/// Every aggregate endpoint group chains off <see cref="MapApiV1Group"/> so
/// authentication, idempotency, anti-forgery, and the <c>api-global</c>
/// rate-limit policy are applied in exactly one place.
/// </remarks>
public static class EndpointGroupExtensions
{
    /// <summary>
    /// Rate-limit policy name for the public surface. Matches the
    /// registration in <c>Program.cs</c>.
    /// </summary>
    public const string ApiGlobalRateLimitPolicy = "api-global";

    /// <summary>
    /// Rate-limit policy name for the sidecar surface. Matches the
    /// registration in <c>Program.cs</c>.
    /// </summary>
    public const string InternalSidecarRateLimitPolicy = "internal-sidecar";

    /// <summary>
    /// Rooted at <c>/api/v1</c>, cookie-authenticated, idempotency-aware,
    /// anti-forgery-protected, rate-limited by <c>api-global</c>. Aggregate
    /// groups (lists, todos, goals…) chain their maps onto the returned
    /// builder.
    /// </summary>
    public static RouteGroupBuilder MapApiV1Group(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1");
        group.RequireAuthorization("RequireUser");
        group.AddEndpointFilter<IdempotencyKeyFilter>();
        group.AddEndpointFilter<RequireAntiforgeryFilter>();
        group.RequireRateLimiting(ApiGlobalRateLimitPolicy);
        return group;
    }

    /// <summary>
    /// Rooted at <c>/internal</c>, AgentService-authenticated, rate-limited
    /// by <c>internal-sidecar</c>, excluded from OpenAPI. No idempotency,
    /// no anti-forgery — the sidecar is a trusted server-to-server caller.
    /// </summary>
    public static RouteGroupBuilder MapInternalGroup(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/internal");
        group.RequireAuthorization("RequireAgentService");
        group.RequireRateLimiting(InternalSidecarRateLimitPolicy);
        group.ExcludeFromDescription();
        return group;
    }
}
