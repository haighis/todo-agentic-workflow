using Violet.Domain.Enums;

namespace Violet.Domain.Notifications;

/// <summary>
/// Per-channel delivery configuration inside a <see cref="NotificationPreference"/>.
/// Only the parent aggregate may construct or mutate instances.
/// </summary>
public sealed class ChannelBinding
{
    private ChannelBinding()
    {
    }

    private ChannelBinding(
        Channel channel,
        bool isEnabled,
        string address,
        TimeOnly? quietHoursStartLocal,
        TimeOnly? quietHoursEndLocal,
        int dailyCap)
    {
        Channel = channel;
        IsEnabled = isEnabled;
        Address = address;
        QuietHoursStartLocal = quietHoursStartLocal;
        QuietHoursEndLocal = quietHoursEndLocal;
        DailyCap = dailyCap;
    }

    public Guid Id { get; private set; }

    /// <summary>FK to the owning <see cref="NotificationPreference.Id"/>.</summary>
    public Guid NotificationPreferenceId { get; private set; }

    public Channel Channel { get; private set; }

    public bool IsEnabled { get; private set; }

    /// <summary>Per-channel address — email, phone, Slack user id, etc.</summary>
    public string Address { get; private set; } = string.Empty;

    /// <summary>Start of quiet hours in the user's local timezone, or null for "no quiet hours".</summary>
    public TimeOnly? QuietHoursStartLocal { get; private set; }

    /// <summary>End of quiet hours in the user's local timezone, or null.</summary>
    public TimeOnly? QuietHoursEndLocal { get; private set; }

    /// <summary>Maximum notifications delivered on this channel per 24h window.</summary>
    public int DailyCap { get; private set; }

    internal static ChannelBinding Create(
        Channel channel,
        bool isEnabled,
        string address,
        TimeOnly? quietHoursStartLocal,
        TimeOnly? quietHoursEndLocal,
        int dailyCap)
        => new(channel, isEnabled, address, quietHoursStartLocal, quietHoursEndLocal, dailyCap);

    internal void Update(
        bool isEnabled,
        string address,
        TimeOnly? quietHoursStartLocal,
        TimeOnly? quietHoursEndLocal,
        int dailyCap)
    {
        IsEnabled = isEnabled;
        Address = address;
        QuietHoursStartLocal = quietHoursStartLocal;
        QuietHoursEndLocal = quietHoursEndLocal;
        DailyCap = dailyCap;
    }

    /// <summary>
    /// Marks the binding as enabled or disabled — used by webhook handlers
    /// (Twilio STOP, SendGrid bounce, Slack OAuth revocation) and by the
    /// signed unsubscribe-link flow. Plan-002 Phase 4.
    /// </summary>
    public void SetEnabled(bool isEnabled) => IsEnabled = isEnabled;

    /// <summary>
    /// Replaces the per-channel address — used by the phone-verification
    /// confirm step (Sms) and the Slack OAuth callback (Slack).
    /// </summary>
    public void SetAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new ArgumentException("Address is required.", nameof(address));
        }
        Address = address;
    }
}
