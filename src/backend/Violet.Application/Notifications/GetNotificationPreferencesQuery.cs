/usr/bin/bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Loads the current user's notification preferences. A preference row is
/// lazily created on first read so callers never see a 404 — the aggregate
/// is effectively singleton-per-user. Plan-007 T30.
/// </summary>
public sealed record GetNotificationPreferencesQuery : IRequest<NotificationPreferenceDto>;

public sealed class GetNotificationPreferencesHandler
    : IRequestHandler<GetNotificationPreferencesQuery, NotificationPreferenceDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public GetNotificationPreferencesHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<NotificationPreferenceDto> Handle(
        GetNotificationPreferencesQuery request,
        CancellationToken cancellationToken)
    {
        var currentUserId = _currentUser.Id;
        var pref = await _db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .Where(p => p.OwnerId == currentUserId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (pref is null)
        {
            pref = NotificationPreference.Create(currentUserId);
            _db.NotificationPreferences.Add(pref);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (pref.OwnerId != currentUserId)
        {
            // Defense-in-depth: should not happen with global query filter,
            // but ensures we never leak another user's preferences.
            pref = NotificationPreference.Create(currentUserId);
            _db.NotificationPreferences.Add(pref);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ToDto(pref);
    }

    internal static NotificationPreferenceDto ToDto(NotificationPreference pref)
    {
        var channels = pref.ChannelBindings
            .Select(b => new ChannelBindingDto(
                b.Channel, b.IsEnabled, b.Address,
                b.QuietHoursStartLocal, b.QuietHoursEndLocal, b.DailyCap))
            .ToList();
        return new NotificationPreferenceDto(pref.Id, channels);
    }
}

