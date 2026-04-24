using System.Collections.Concurrent;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Testing;

/// <summary>
/// In-process <see cref="IChannelDispatcher"/> that records every send into
/// <see cref="Sends"/> instead of making a wire call. Plan-002 T18.
/// </summary>
/// <remarks>
/// Tests can register an instance per channel (or use the
/// <see cref="WithChannel"/> factory) and replace the production registry
/// entries with these to assert the dispatcher pipeline's behaviour without
/// reaching SendGrid / Slack / Twilio. The default constructor produces a
/// fallback dispatcher (<see cref="Channel.None"/>); supply an explicit
/// channel via <see cref="WithChannel"/> when wiring against a specific one.
/// </remarks>
public sealed class TestDispatcher : IChannelDispatcher
{
    private readonly Channel _channel;
    private readonly Func<OutboundMessage, DispatchResult> _responder;

    public TestDispatcher() : this(Channel.None, _ => DispatchResult.Ok($"test:{Guid.NewGuid():N}"))
    {
    }

    public TestDispatcher(Channel channel, Func<OutboundMessage, DispatchResult> responder)
    {
        _channel = channel;
        _responder = responder ?? throw new ArgumentNullException(nameof(responder));
    }

    public Channel Channel => _channel;

    /// <summary>Records a copy of every outbound message handed to <see cref="SendAsync"/>.</summary>
    public ConcurrentBag<OutboundMessage> Sends { get; } = new();

    public Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
    {
        Sends.Add(message);
        return Task.FromResult(_responder(message));
    }

    /// <summary>
    /// Convenience factory that always succeeds with a synthetic provider id.
    /// </summary>
    public static TestDispatcher WithChannel(Channel channel)
        => new(channel, _ => DispatchResult.Ok($"test:{channel}:{Guid.NewGuid():N}"));
}
