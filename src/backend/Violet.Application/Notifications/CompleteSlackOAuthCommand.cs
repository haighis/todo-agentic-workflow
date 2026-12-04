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
/// Records the Slack bot token that the caller's OAuth grant produced.
/// Plan-002 T29.
/// </summary>
/// <remarks>
/// The HTTP endpoint talks to Slack's <c>oauth.v2.access</c> API directly
/// (so tests can point it at a WireMock stub) and then hands the resulting
/// <c>(botToken, channelId)</c> pair to this command for persistence. The
/// pair is written into the user's Slack <see cref="ChannelBinding.Address"/>
/// using the legacy <c>"&lt;token&gt;|&lt;channel&gt;"</c> tuple format that the
/// existing <see cref="Violet.Infrastructure.Notifications.SlackDispatcher"/>
/// already splits on — a dedicated encrypted <c>ProviderToken</c> column is
/// deferred to a later iteration.
/// </remarks>
public sealed record CompleteSlackOAuthCommand(string BotToken, string ChannelId) : IRequest;

public sealed class CompleteSlackOAuthHandler : IRequestHandler<CompleteSlackOAuthCommand>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly ILogger<CompleteSlackOAuthHandler> _logger;

    public CompleteSlackOAuthHandler(
        IVioletDbContext db,
        ICurrentUser currentUser,
        IClock clock,
        ILogger<CompleteSlackOAuthHandler> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task Handle(CompleteSlackOAuthCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.BotToken))
        {
            throw new ArgumentException("Bot token is required.", nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.ChannelId))
        {
            throw new ArgumentException("Channel id is required.", nameof(request));
        }

        var currentUserId = _currentUser.Id;
        var address = $"{request.BotToken}|{request.ChannelId}";
        var pref = await _db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .Where(p => p.OwnerId == currentUserId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (pref is null)
        {
            pref = NotificationPreference.Create(currentUserId);
            _db.NotificationPreferences.Add(pref);
        }
        else if (pref.OwnerId != currentUserId)
        {
            // Defense-in-depth: should not happen with global query filter.
            pref = NotificationPreference.Create(currentUserId);
            _db.NotificationPreferences.Add(pref);
        }

        var existing = pref.FindBinding(Channel.Slack);
        if (existing is null)
        {
            pref.Upsert(Channel.Slack, isEnabled: true, address: address,
                quietHoursStartLocal: null, quietHoursEndLocal: null, dailyCap: 0);
        }
        else
        {
            existing.SetAddress(address);
            existing.SetEnabled(true);
        }

        _db.NotificationAuditEntries.Add(NotificationAuditEntry.Record(
            ownerId: _currentUser.Id,
            channel: Channel.Slack,
            eventType: "SlackGrantInstalled",
            source: "slack-oauth-callback",
            detail: null,
            occurredUtc: _clock.UtcNow));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("Slack OAuth grant stored for user {UserId}.", _currentUser.Id);
    }
}

