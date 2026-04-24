using Microsoft.Extensions.Logging;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Fallback dispatcher used when:
/// <list type="bullet">
///   <item>The user's binding is for a channel without a registered provider.</item>
///   <item>The dispatcher pipeline routes to <see cref="Channel.None"/> as a globally-disabled sentinel.</item>
///   <item>Tests want a "delivery happened" outcome without making a wire call.</item>
/// </list>
/// Plan-002 T8.
/// </summary>
public sealed class NoOpDispatcher : IChannelDispatcher
{
    private readonly ILogger<NoOpDispatcher> _logger;

    public NoOpDispatcher(ILogger<NoOpDispatcher> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Channel Channel => Channel.None;

    public Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
    {
        _logger.LogWarning(
            "NoOpDispatcher swallowed a notification for user {UserId} (template {TemplateId}).",
            message.UserId, message.TemplateId);
        return Task.FromResult(DispatchResult.Ok(providerMessageId: $"noop:{Guid.NewGuid():N}"));
    }
}
