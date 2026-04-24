using MediatR;
using Microsoft.Extensions.Logging;
using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Sends a test notification on a named channel. Plan-007 T30.
/// </summary>
/// <remarks>
/// TODO(plan-002): real delivery is owned by the notification dispatcher
/// (ADR-002). For Sprint 3 the handler logs "Test notification would send via
/// {channel}" and returns success so the UI flow can be wired end-to-end.
/// </remarks>
public sealed record SendTestNotificationCommand(Channel Channel) : IRequest;

public sealed class SendTestNotificationHandler : IRequestHandler<SendTestNotificationCommand>
{
    private readonly ILogger<SendTestNotificationHandler> _logger;

    public SendTestNotificationHandler(ILogger<SendTestNotificationHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task Handle(SendTestNotificationCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Test notification would send via {Channel}. TODO(plan-002): wire into the real dispatcher.",
            request.Channel);
        return Task.CompletedTask;
    }
}
