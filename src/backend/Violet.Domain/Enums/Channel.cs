namespace Violet.Domain.Enums;

/// <summary>Notification delivery channel (ADR-005 enum table).</summary>
public enum Channel
{
    /// <summary>
    /// Sentinel "no delivery" channel. Routed by the registry to the
    /// <c>NoOpDispatcher</c> for the global-disable / unknown-binding fallback;
    /// never persisted as a real <c>ChannelBinding</c>.
    /// </summary>
    None = -1,
    Email = 0,
    Slack = 1,
    Sms = 2,
}
