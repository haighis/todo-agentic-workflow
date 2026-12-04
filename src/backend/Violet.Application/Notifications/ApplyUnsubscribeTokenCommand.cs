/usr/bin/bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Applies a previously-validated signed unsubscribe payload — disables the
/// matching binding and appends an audit row. Plan-002 T30 / T31.
/// </summary>
/// <remarks>
/// The HTTP layer is responsible for validating the signed token (via
/// <c>UnsubscribeTokenFactory</c>) and extracting <paramref name="UserId"/> +
/// <paramref name="Channel"/>. This handler just applies the mutation; it
/// runs anonymously under an impersonation scope the endpoint establishes
/// before invocation.
/// </remarks>
public sealed record ApplyUnsubscribeTokenCommand(Guid UserId, Channel Channel, string Source)
    : IRequest<ApplyUnsubscribeTokenResult>;

public sealed record ApplyUnsubscribeTokenResult(bool BindingFound, bool AlreadyDisabled);

public sealed class ApplyUnsubscribeTokenHandler
    : IRequestHandler<ApplyUnsubscribeTokenCommand, ApplyUnsubscribeTokenResult>
{
    private readonly IVioletDbContext _db;
    private readonly IClock _clock;
    private readonly ILogger<ApplyUnsubscribeTokenHandler> _logger;

    public ApplyUnsubscribeTokenHandler(
        IVioletDbContext db, IClock clock, ILogger<ApplyUnsubscribeTokenHandler> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ApplyUnsubscribeTokenResult> Handle(
        ApplyUnsubscribeTokenCommand request, CancellationToken cancellationToken)
    {
        var pref = await _db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .Where(p => p.OwnerId == request.UserId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (pref is null)
        {
            return new ApplyUnsubscribeTokenResult(BindingFound: false, AlreadyDisabled: false);
        }

        // Defense-in-depth: verify the loaded entity matches the request UserId.
        if (pref.OwnerId != request.UserId)
        {
            return new ApplyUnsubscribeTokenResult(BindingFound: false, AlreadyDisabled: false);
        }
        var binding = pref.FindBinding(request.Channel);
        if (binding is null)
        {
            return new ApplyUnsubscribeTokenResult(BindingFound: false, AlreadyDisabled: false);
        }

        var wasDisabled = !binding.IsEnabled;
        binding.SetEnabled(false);

        if (!wasDisabled)
        {
            _db.NotificationAuditEntries.Add(NotificationAuditEntry.Record(
                ownerId: request.UserId,
                channel: request.Channel,
                eventType: "Unsubscribed",
                source: request.Source,
                detail: null,
                occurredUtc: _clock.UtcNow));
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "Unsubscribe applied for user {UserId} channel {Channel} via {Source}.",
            request.UserId, request.Channel, request.Source);
        return new ApplyUnsubscribeTokenResult(BindingFound: true, AlreadyDisabled: wasDisabled);
    }
}

