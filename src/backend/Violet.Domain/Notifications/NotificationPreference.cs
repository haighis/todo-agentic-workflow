using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Notifications;

/// <summary>
/// Singleton-per-user settings aggregate for outbound notifications. Owns one
/// <see cref="ChannelBinding"/> per <see cref="Channel"/>; uniqueness per
/// channel is enforced both here and by a database index.
/// </summary>
public sealed class NotificationPreference : Entity, IOwnedByUser
{
    private readonly List<ChannelBinding> _channelBindings = new();

    private NotificationPreference()
    {
    }

    private NotificationPreference(Guid ownerId)
    {
        OwnerId = ownerId;
    }

    public Guid OwnerId { get; private set; }

    public IReadOnlyCollection<ChannelBinding> ChannelBindings => _channelBindings.AsReadOnly();

    public static NotificationPreference Create(Guid ownerId)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new NotificationPreference(ownerId);
    }

    /// <summary>
    /// Inserts a binding for <paramref name="channel"/> or overwrites the
    /// existing one. Enforces the "at most one binding per channel" invariant.
    /// </summary>
    public ChannelBinding Upsert(
        Channel channel,
        bool isEnabled,
        string address,
        TimeOnly? quietHoursStartLocal,
        TimeOnly? quietHoursEndLocal,
        int dailyCap)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            throw new ArgumentException("Address is required.", nameof(address));
        }
        if (dailyCap < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dailyCap));
        }

        var existing = _channelBindings.FirstOrDefault(b => b.Channel == channel);
        if (existing is null)
        {
            var binding = ChannelBinding.Create(
                channel, isEnabled, address, quietHoursStartLocal, quietHoursEndLocal, dailyCap);
            _channelBindings.Add(binding);
            return binding;
        }

        existing.Update(isEnabled, address, quietHoursStartLocal, quietHoursEndLocal, dailyCap);
        return existing;
    }

    /// <summary>Removes a binding for the given channel, if present.</summary>
    public void Remove(Channel channel)
    {
        var existing = _channelBindings.FirstOrDefault(b => b.Channel == channel);
        if (existing is not null)
        {
            _channelBindings.Remove(existing);
        }
    }

    /// <summary>
    /// Returns the binding for <paramref name="channel"/> or <c>null</c> when
    /// the user has none configured. Plan-002 Phase 4 — used by webhook
    /// handlers (Twilio STOP, unsubscribe link) that need to flip a single
    /// binding's enabled flag without rewriting the entire preference set.
    /// </summary>
    public ChannelBinding? FindBinding(Channel channel)
        => _channelBindings.FirstOrDefault(b => b.Channel == channel);
}
