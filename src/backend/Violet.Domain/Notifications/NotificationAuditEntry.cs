using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Notifications;

/// <summary>
/// Append-only audit row capturing user-visible "something changed about a
/// notification channel" events: STOP keyword received, unsubscribe link
/// clicked, Slack OAuth grant revoked, channel re-enabled. Plan-002 T26.
/// </summary>
/// <remarks>
/// Distinct from <see cref="FailedDispatch"/> — that one is a per-send
/// diagnostic. The audit entry records compliance-shaped events the user (and
/// support) needs to see in the preferences UI to understand why a channel is
/// off. Owned by the user the event applies to so the global query filter
/// keeps reads scoped per ADR-005.
/// </remarks>
public sealed class NotificationAuditEntry : Entity, IOwnedByUser
{
    private NotificationAuditEntry()
    {
    }

    private NotificationAuditEntry(
        Guid ownerId,
        Channel channel,
        string eventType,
        string? source,
        string? detail,
        DateTime occurredUtc)
    {
        OwnerId = ownerId;
        Channel = channel;
        EventType = eventType;
        Source = source;
        Detail = detail;
        OccurredUtc = occurredUtc;
    }

    public Guid OwnerId { get; private set; }

    public Channel Channel { get; private set; }

    /// <summary>
    /// Discriminator string. Sprint-5 vocabulary:
    /// <c>StopRequested</c> (Twilio inbound STOP), <c>Unsubscribed</c> (signed
    /// link), <c>VerificationStarted</c>, <c>VerificationConfirmed</c>,
    /// <c>SlackGrantRevoked</c>, <c>SlackGrantInstalled</c>, <c>BounceReceived</c>.
    /// </summary>
    public string EventType { get; private set; } = string.Empty;

    /// <summary>Free-form provenance: <c>twilio-webhook</c>, <c>unsubscribe-link</c>, etc.</summary>
    public string? Source { get; private set; }

    /// <summary>Optional human-readable context. Never carries provider tokens or PII.</summary>
    public string? Detail { get; private set; }

    public DateTime OccurredUtc { get; private set; }

    public static NotificationAuditEntry Record(
        Guid ownerId,
        Channel channel,
        string eventType,
        string? source,
        string? detail,
        DateTime occurredUtc)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(eventType))
        {
            throw new ArgumentException("Event type is required.", nameof(eventType));
        }
        return new NotificationAuditEntry(ownerId, channel, eventType, source, detail, occurredUtc);
    }
}
