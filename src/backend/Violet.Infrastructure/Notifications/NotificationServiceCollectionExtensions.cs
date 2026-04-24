using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SendGrid;
using Violet.Application.Notifications;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// DI composition for the notification stack. Plan-002 T9 / T11.
/// </summary>
/// <remarks>
/// One call from <c>Program.cs</c> wires:
/// <list type="bullet">
///   <item>Options binding for SendGrid / Slack / Twilio / AgentSidecar with
///         <c>ValidateDataAnnotations + ValidateOnStart</c>; validation is
///         relaxed in Development and Test (empty-string sentinels are
///         accepted) so a fresh clone boots without real credentials.</item>
///   <item>Named <see cref="IHttpClientFactory"/> entries for Slack, Twilio,
///         and the agent sidecar.</item>
///   <item>One <see cref="IChannelDispatcher"/> per provider plus the
///         <c>NoOp</c> fallback, fronted by <see cref="NotificationChannelRegistry"/>.</item>
///   <item>The template renderer, daily-cap counter, retry policy entry
///         points, and the Hangfire-backed scheduler.</item>
/// </list>
/// </remarks>
public static class NotificationServiceCollectionExtensions
{
    public static IServiceCollection AddVioletNotifications(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (services is null) { throw new ArgumentNullException(nameof(services)); }
        if (configuration is null) { throw new ArgumentNullException(nameof(configuration)); }
        if (environment is null) { throw new ArgumentNullException(nameof(environment)); }

        var enforce = !environment.IsDevelopment() && !environment.IsEnvironment("Test");

        var sendGrid = services.AddOptions<SendGridOptions>()
            .Bind(configuration.GetSection(SendGridOptions.SectionName));
        var slack = services.AddOptions<SlackOptions>()
            .Bind(configuration.GetSection(SlackOptions.SectionName));
        var twilio = services.AddOptions<TwilioOptions>()
            .Bind(configuration.GetSection(TwilioOptions.SectionName));
        var sidecar = services.AddOptions<AgentSidecarOptions>()
            .Bind(configuration.GetSection(AgentSidecarOptions.SectionName));

        if (enforce)
        {
            sendGrid.ValidateDataAnnotations().ValidateOnStart();
            slack.ValidateDataAnnotations().ValidateOnStart();
            twilio.ValidateDataAnnotations().ValidateOnStart();
            sidecar.ValidateDataAnnotations().ValidateOnStart();
        }

        // SendGrid SDK client. The SendGrid SDK's HttpClient is owned by the
        // client itself; we still register the client as a singleton so the
        // dispatcher can resolve it as a scoped dependency.
        services.AddSingleton<ISendGridClient>(sp =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<SendGridOptions>>().CurrentValue;
            return new SendGridClient(opts.ApiKey ?? string.Empty);
        });

        services.AddHttpClient(SlackDispatcher.HttpClientName);
        services.AddHttpClient(TwilioDispatcher.HttpClientName);
        services.AddHttpClient(AgentSidecarClient.HttpClientName);

        services.AddScoped<IChannelDispatcher, SendGridDispatcher>();
        services.AddScoped<IChannelDispatcher, SlackDispatcher>();
        services.AddScoped<IChannelDispatcher, TwilioDispatcher>();
        services.AddScoped<IChannelDispatcher, NoOpDispatcher>();

        services.AddSingleton<INotificationChannelRegistry, NotificationChannelRegistry>(sp =>
        {
            // The registry needs every dispatcher; resolve them in a one-shot
            // scope so the scoped lifetimes are honoured for construction.
            var scope = sp.CreateScope();
            return new NotificationChannelRegistry(
                scope.ServiceProvider.GetServices<IChannelDispatcher>());
        });

        services.AddSingleton<INotificationTemplateRenderer, BuiltInNotificationTemplateRenderer>();
        services.AddSingleton<IDailyDispatchCap, InMemoryDailyDispatchCap>();
        services.AddSingleton<IAgentSidecarClient, AgentSidecarClient>();

        services.AddScoped<INotificationScheduler, HangfireNotificationScheduler>();
        services.AddScoped<NotificationJob>();
        services.AddScoped<NotificationRecurringJobs>();

        // Plan-002 Phase 4 — signed unsubscribe tokens. Resolves
        // IDataProtectionProvider which is registered by the host in Program.cs
        // (AddDataProtection or the ASP.NET default stack).
        services.AddSingleton<UnsubscribeTokenFactory>();

        // Plan-002 Phase 4 — per-user/per-channel verification-attempt
        // rate-limit counter. In-memory for Sprint 5; TODO(plan-002-later):
        // swap for Redis-backed store so multi-node hosts share the cap.
        services.AddSingleton<IVerificationAttemptLimiter, InMemoryVerificationAttemptLimiter>();

        return services;
    }
}
