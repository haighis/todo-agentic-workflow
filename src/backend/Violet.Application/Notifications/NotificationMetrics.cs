using Prometheus;

namespace Violet.Application.Notifications;

/// <summary>
/// Centralised Prometheus metric handles for the notification dispatcher.
/// Plan-002 T11.
/// </summary>
/// <remarks>
/// Statics keep registration to a single collector lookup per process; the
/// dispatcher / job code calls into these from every wire send. Phase 5 of
/// plan-002 expands the histogram buckets and adds dead-letter / provider
/// error counters on top of these handles — keep new metric definitions in
/// this file so the catalogue stays one place.
/// </remarks>
public static class NotificationMetrics
{
    public static readonly Counter Dispatched = Metrics.CreateCounter(
        "notifications_dispatched_total",
        "Outbound notifications dispatched, labelled by channel and outcome.",
        new CounterConfiguration
        {
            LabelNames = new[] { "channel", "outcome" },
        });

    public static readonly Counter Retries = Metrics.CreateCounter(
        "notifications_retries_total",
        "Retry attempts recorded by the dispatcher, labelled by channel and reason.",
        new CounterConfiguration
        {
            LabelNames = new[] { "channel", "reason" },
        });

    public static readonly Histogram DispatchDuration = Metrics.CreateHistogram(
        "notification_dispatch_duration_seconds",
        "Wall-clock duration of dispatcher.SendAsync per channel + outcome.",
        new HistogramConfiguration
        {
            LabelNames = new[] { "channel", "outcome" },
            Buckets = Histogram.ExponentialBuckets(start: 0.01, factor: 2, count: 12),
        });

    /// <summary>
    /// Inbound webhook events received, labelled by provider and event type.
    /// Plan-002 T32.
    /// </summary>
    public static readonly Counter WebhooksReceived = Metrics.CreateCounter(
        "notification_webhooks_received_total",
        "Inbound provider webhook events received by the API.",
        new CounterConfiguration
        {
            LabelNames = new[] { "provider", "event_type" },
        });

    /// <summary>
    /// Webhook requests rejected because the HMAC / signature did not validate.
    /// Plan-002 T32.
    /// </summary>
    public static readonly Counter WebhookSignatureFailures = Metrics.CreateCounter(
        "notification_webhook_signature_failures_total",
        "Webhook requests rejected due to an invalid signature header.",
        new CounterConfiguration
        {
            LabelNames = new[] { "provider" },
        });

    /// <summary>
    /// User unsubscribes recorded, labelled by channel + the route that caused
    /// the binding to flip off (<c>user</c>, <c>stop-sms</c>,
    /// <c>unsubscribe-link</c>). Plan-002 T32.
    /// </summary>
    public static readonly Counter Unsubscribes = Metrics.CreateCounter(
        "notification_unsubscribes_total",
        "User-visible unsubscribes recorded, by channel and source of the change.",
        new CounterConfiguration
        {
            LabelNames = new[] { "channel", "source" },
        });
}
