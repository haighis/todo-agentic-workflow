using Microsoft.AspNetCore.Routing;

namespace Violet.Api.Endpoints;

/// <summary>
/// Aggregates every per-aggregate endpoint-group registration into a single
/// <see cref="MapEndpoints"/> call. <c>Program.cs</c> invokes this once after
/// the service pipeline is configured. Future aggregate groups (lists, todos,
/// goals, today, conversations, me, notification-preferences, scheduled-jobs)
/// chain off the same method so the composition root stays a single
/// line — plan-007 T1.
/// </summary>
public static class EndpointRegistry
{
    /// <summary>
    /// Chains every endpoint-group extension onto the root
    /// <see cref="IEndpointRouteBuilder"/>. Order is insignificant because
    /// each <c>Map*Endpoints</c> call is self-contained, but the grouping
    /// mirrors the ADR-007 route catalogue: operational → auth → internal →
    /// (phase 4–6 aggregates added later).
    /// </summary>
    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapOperationalEndpoints();
        app.MapAuthEndpoints();
        app.MapInternalEndpoints();

        // Phase 4–6 aggregates.
        app.MapMeEndpoints();
        app.MapListEndpoints();
        app.MapTodoEndpoints();
        app.MapGoalEndpoints();
        app.MapTodayEndpoints();
        app.MapConversationEndpoints();
        app.MapNotificationEndpoints();
        app.MapNotificationWebhookEndpoints();
        app.MapScheduledJobEndpoints();

        return app;
    }
}
