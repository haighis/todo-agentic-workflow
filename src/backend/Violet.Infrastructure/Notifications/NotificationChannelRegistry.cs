using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Default <see cref="INotificationChannelRegistry"/> implementation. Walks
/// every registered <see cref="IChannelDispatcher"/> on construction and
/// indexes them by <see cref="IChannelDispatcher.Channel"/>. Plan-002 T2/T9.
/// </summary>
public sealed class NotificationChannelRegistry : INotificationChannelRegistry
{
    private readonly IReadOnlyDictionary<Channel, IChannelDispatcher> _byChannel;
    private readonly IChannelDispatcher _fallback;

    public NotificationChannelRegistry(IEnumerable<IChannelDispatcher> dispatchers)
    {
        if (dispatchers is null)
        {
            throw new ArgumentNullException(nameof(dispatchers));
        }

        var byChannel = new Dictionary<Channel, IChannelDispatcher>();
        IChannelDispatcher? fallback = null;
        foreach (var dispatcher in dispatchers)
        {
            if (dispatcher.Channel == Channel.None)
            {
                if (fallback is not null)
                {
                    throw new InvalidOperationException(
                        "Multiple IChannelDispatcher instances claim Channel.None.");
                }
                fallback = dispatcher;
                continue;
            }
            if (byChannel.ContainsKey(dispatcher.Channel))
            {
                throw new InvalidOperationException(
                    $"Multiple IChannelDispatcher instances claim Channel.{dispatcher.Channel}.");
            }
            byChannel[dispatcher.Channel] = dispatcher;
        }

        _byChannel = byChannel;
        _fallback = fallback
            ?? throw new InvalidOperationException(
                "No fallback IChannelDispatcher registered for Channel.None.");
    }

    public IChannelDispatcher Resolve(Channel channel)
    {
        if (channel == Channel.None)
        {
            return _fallback;
        }
        return _byChannel.TryGetValue(channel, out var dispatcher) ? dispatcher : _fallback;
    }
}
