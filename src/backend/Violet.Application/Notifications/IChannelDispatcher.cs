using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Per-channel send abstraction. Plan-002 T1.
/// </summary>
/// <remarks>
/// Each provider (SendGrid, Slack, Twilio) implements one
/// <see cref="IChannelDispatcher"/>. The dispatcher receives a fully rendered
/// <see cref="OutboundMessage"/> and is responsible only for the wire-call to
/// the provider plus translating the response into a <see cref="DispatchResult"/>.
/// All policy decisions (preference lookup, quiet hours, daily caps,
/// idempotency-key derivation, retry, and routing) are owned by the
/// dispatcher pipeline that sits above the channel.
/// </remarks>
public interface IChannelDispatcher
{
    /// <summary>The <see cref="Channel"/> enum value this dispatcher serves.</summary>
    Channel Channel { get; }

    /// <summary>
    /// Sends <paramref name="message"/> via the underlying provider. Returns a
    /// <see cref="DispatchResult"/> describing success, the provider's message
    /// id, and any retry hint. Implementations must not throw for provider
    /// errors — translate to <see cref="DispatchResult"/> instead so the
    /// retry/audit pipeline can react uniformly.
    /// </summary>
    Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct);
}

/// <summary>Wire shape for an outbound notification handed to a channel.</summary>
/// <param name="UserId">Recipient user id (used for log scope + idempotency key).</param>
/// <param name="Address">Per-channel address (email, phone E.164, Slack channel id, etc.).</param>
/// <param name="Subject">Subject / title — used by Email; ignored by SMS; optional Slack header.</param>
/// <param name="Body">Plain-text body fallback. SMS uses this verbatim (truncated upstream).</param>
/// <param name="TemplateId">
/// Provider-side template id. SendGrid resolves this to a Dynamic Template;
/// Slack/Twilio implementations may treat it as a hint or ignore it.
/// </param>
/// <param name="TemplateData">Substitutions handed to the provider's template engine.</param>
/// <param name="IdempotencyKey">
/// Caller-derived per-send key. Forwarded to the provider as a dedup hint
/// (SendGrid: <c>X-Message-Id</c>, Twilio: <c>Idempotency-Key</c>, Slack:
/// custom request header). Empty string means "no idempotency hint".
/// </param>
public sealed record OutboundMessage(
    Guid UserId,
    string Address,
    string Subject,
    string Body,
    string TemplateId,
    IReadOnlyDictionary<string, string> TemplateData,
    string IdempotencyKey = "");

/// <summary>Per-send outcome handed back from a dispatcher.</summary>
/// <param name="Success">True if the provider acknowledged the send.</param>
/// <param name="ProviderMessageId">Provider-assigned id (SendGrid X-Message-Id / Twilio sid / Slack ts).</param>
/// <param name="ErrorCode">Provider-reported error code on failure; null on success.</param>
/// <param name="ErrorMessage">Human-readable error on failure.</param>
/// <param name="RetryAfterSeconds">
/// Hint from the provider for transient failures (HTTP 429 / 503 / Twilio 20429).
/// 0 means "no hint — let the retry policy decide".
/// </param>
/// <param name="IsTransient">True when the failure is worth retrying (5xx, 429, network).</param>
public sealed record DispatchResult(
    bool Success,
    string? ProviderMessageId,
    string? ErrorCode,
    string? ErrorMessage,
    int RetryAfterSeconds,
    bool IsTransient = false)
{
    public static DispatchResult Ok(string? providerMessageId)
        => new(true, providerMessageId, null, null, 0);

    public static DispatchResult Transient(string? code, string? message, int retryAfterSeconds = 0)
        => new(false, null, code, message, retryAfterSeconds, IsTransient: true);

    public static DispatchResult Permanent(string? code, string? message)
        => new(false, null, code, message, 0, IsTransient: false);
}
