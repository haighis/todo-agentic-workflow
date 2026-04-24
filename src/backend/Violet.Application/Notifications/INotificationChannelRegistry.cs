using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Resolves the right <see cref="IChannelDispatcher"/> for a given
/// <see cref="Channel"/> at runtime. Plan-002 T2.
/// </summary>
/// <remarks>
/// All dispatchers are registered as <see cref="IChannelDispatcher"/> in DI;
/// the registry walks the enumerable on construction and indexes them by
/// <see cref="IChannelDispatcher.Channel"/>. Two dispatchers claiming the same
/// channel is a configuration error and throws on registry construction.
/// </remarks>
public interface INotificationChannelRegistry
{
    /// <summary>
    /// Returns the dispatcher for <paramref name="channel"/>, or the
    /// <see cref="Channel.None"/> dispatcher (no-op) when no concrete provider
    /// is registered for the requested channel.
    /// </summary>
    IChannelDispatcher Resolve(Channel channel);
}
