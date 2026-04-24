using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Notifications;

/// <summary>
/// Audit row recording a give-up after the retry policy exhausted its budget
/// (transient failures) or a permanent provider rejection. Plan-002 T12.
/// </summary>
/// <remarks>
/// Retained for diagnostics and to feed the eventual retry/dead-letter UI;
/// users can read their own rows via the existing <c>ScheduledJob</c> envelope.
/// Owned by the same user as the originating notification so the global query
/// filter pins reads to the right tenant.
/// </remarks>
public sealed class FailedDispatch : Entity, IOwnedByUser
{
    private FailedDispatch()
    {
    }

    private FailedDispatch(
        Guid ownerId,
        Channel channel,
        string templateId,
        string? providerMessageId,
        string? errorCode,
        string? errorMessage,
        int attempts,
        bool wasTransient,
        DateTime occurredUtc)
    {
        OwnerId = ownerId;
        Channel = channel;
        TemplateId = templateId;
        ProviderMessageId = providerMessageId;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        Attempts = attempts;
        WasTransient = wasTransient;
        OccurredUtc = occurredUtc;
    }

    public Guid OwnerId { get; private set; }

    public Channel Channel { get; private set; }

    public string TemplateId { get; private set; } = string.Empty;

    /// <summary>
    /// Provider-assigned message id (SendGrid X-Message-Id / Twilio sid /
    /// Slack ts) captured from the last send attempt. Nullable because
    /// classification may fail before the provider returned an id. Used by the
    /// Phase 4 webhook handlers to correlate status callbacks back to the row.
    /// </summary>
    public string? ProviderMessageId { get; private set; }

    public string? ErrorCode { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>Total attempts including the failed one.</summary>
    public int Attempts { get; private set; }

    /// <summary>True when the dispatcher classified the final failure as transient.</summary>
    public bool WasTransient { get; private set; }

    public DateTime OccurredUtc { get; private set; }

    public static FailedDispatch Record(
        Guid ownerId,
        Channel channel,
        string templateId,
        string? errorCode,
        string? errorMessage,
        int attempts,
        bool wasTransient,
        DateTime occurredUtc,
        string? providerMessageId = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(templateId))
        {
            throw new ArgumentException("Template id is required.", nameof(templateId));
        }
        if (attempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attempts));
        }
        return new FailedDispatch(
            ownerId, channel, templateId, providerMessageId, errorCode, errorMessage, attempts, wasTransient, occurredUtc);
    }

    /// <summary>
    /// Records a provider status update arriving via webhook (Twilio status
    /// callback, SendGrid event batch). <paramref name="newStatusCode"/> is the
    /// provider's canonical status string (<c>delivered</c>, <c>bounce</c>,
    /// <c>failed</c>, etc.) which replaces the stored <see cref="ErrorCode"/>.
    /// </summary>
    public void UpdateStatusFromWebhook(string? newStatusCode, string? reason, DateTime occurredUtc)
    {
        ErrorCode = newStatusCode;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            ErrorMessage = reason;
        }
        OccurredUtc = occurredUtc;
    }
}
