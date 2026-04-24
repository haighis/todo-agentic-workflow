namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Static enumeration of the call sites permitted to bypass the global query
/// filter via <c>EntityFrameworkQueryableExtensions.IgnoreQueryFilters&lt;T&gt;</c>.
/// Any caller not listed here is a policy violation per ADR-006 §EF Core
/// enforcement / plan-006 T22 — the multi-tenancy story depends on bypasses
/// being deliberate and reviewable in one place.
/// </summary>
/// <remarks>
/// The companion test <c>IgnoreQueryFiltersWhitelistTests</c> walks the IL
/// of <c>Violet.Api</c>, <c>Violet.Application</c>, and <c>Violet.Infrastructure</c>
/// and asserts every <c>call</c>/<c>callvirt</c> to
/// <c>IgnoreQueryFilters&lt;T&gt;</c> originates in one of these methods.
///
/// Entries are formatted as <c>"FullyQualifiedTypeName.MethodName"</c> —
/// overloads collapse to the same entry because the IL walker keys on method
/// name, not signature. Add new entries only with explicit ADR language.
/// </remarks>
public static class IgnoreQueryFiltersWhitelist
{
    /// <summary>
    /// Case-sensitive set of <c>"Namespace.Type.Method"</c> tokens that may
    /// legitimately call <c>IgnoreQueryFilters</c>.
    /// </summary>
    public static readonly IReadOnlySet<string> AllowedCallers = new HashSet<string>(StringComparer.Ordinal)
    {
        // Auth provisioning — looks up Users before a request scope exists.
        "Violet.Infrastructure.Auth.ExternalIdentityResolver.ResolveOrCreateAsync",

        // /auth/me and /auth/complete-profile resolve the caller's own User
        // row — the global filter excludes it because the User aggregate is
        // exempt from ownership. These are self-reads, not cross-tenant leaks.
        "Violet.Api.Endpoints.AuthEndpoints.Me",
        "Violet.Api.Endpoints.AuthEndpoints.CompleteProfilePost",

        // Agent sidecar bearer auth — resolves the acting user outside of any
        // cookie-backed principal scope. Plan-006 T33.
        "Violet.Api.Auth.AgentServiceAuthenticationHandler.HandleAuthenticateAsync",

        // Internal sidecar endpoints — the ownership check against
        // X-Acting-User-Id lives inside the handler and is what authorises
        // the load, not the query filter. Plan-006 T39.
        "Violet.Api.Endpoints.InternalEndpoints.PostMessage",

        // Plan-007 Phase 5.5 internal handlers — same rationale as the
        // Sprint-2 stub above: the AgentService principal authenticated
        // X-Acting-User-Id, and each handler enforces the explicit
        // OwnerId == ICurrentUser.Id check before returning data.
        "Violet.Application.Internal.PersistMessageHandler.Handle",
        "Violet.Application.Internal.GetConversationContextHandler.Handle",
        "Violet.Application.Internal.ScoreNudgesHandler.Handle",

        // Plan-002 Phase 3 — the Hangfire job entry point loads the
        // ScheduledJob row before the impersonation scope is established,
        // then jumps into the owner's scope for the dispatcher pipeline.
        "Violet.Infrastructure.Notifications.NotificationJob.RunAsync",

        // Plan-002 Phase 3 — recurring jobs iterate the user catalogue
        // outside of any one user's scope to fan out per-user work.
        "Violet.Infrastructure.Notifications.NotificationRecurringJobs.EnumerateUserIdsAsync",
        "Violet.Infrastructure.Notifications.NotificationRecurringJobs.PruneConversationsAsync",

        // Plan-002 Phase 4 — dev-only endpoint-auth bootstrap that seeds /
        // looks up a User before a tenant scope exists. Only runs in
        // Development/Test environments; production hosts never reach it.
        "Violet.Api.Auth.DevelopmentAuthUserSeed.EnsureUserAsync",

        // Plan-002 Phase 4 — webhook handlers run anonymously (no cookie,
        // no user). The caller is identified by the provider's HMAC
        // signature; we then resolve the owning user from the provider
        // message id / From number and establish an impersonation scope
        // before mutating aggregate state.
        "Violet.Api.Endpoints.NotificationWebhookEndpoints.TwilioStatusAsync",
        "Violet.Api.Endpoints.NotificationWebhookEndpoints.TwilioStopAsync",
        "Violet.Api.Endpoints.NotificationWebhookEndpoints.SendGridEventsAsync",

        // Plan-002 Phase 4 — anonymous unsubscribe endpoints (POST JSON +
        // GET HTML page). Identity is proven by the signed token, not a
        // cookie. Binding lookup uses IgnoreQueryFilters before
        // impersonating the token's owner for the update.
        "Violet.Api.Endpoints.NotificationEndpoints.UnsubscribePost",
        "Violet.Api.Endpoints.NotificationEndpoints.UnsubscribePage",

        // Future maintenance / seed hooks — named up front so adding them
        // later doesn't require reopening the whitelist.
        // Plan-006 T22 spec: these don't exist yet, but we reserve the names.
        "Violet.Infrastructure.Persistence.Migrator.SeedAsync",
        "Violet.Infrastructure.Persistence.MaintenanceJobs.PruneOrphans",
    };
}
