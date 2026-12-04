/usr/bin/bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
bash: warning: setlocale: LC_ALL: cannot change locale (en_US.UTF-8): No such file or directory
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Full-replacement semantics for <c>PUT /api/v1/notification-preferences</c>.
/// Every channel not present in <paramref name="Channels"/> is removed; every
/// channel present is upserted. Plan-007 T30.
/// </summary>
public sealed record ReplaceNotificationPreferencesCommand(
    IReadOnlyList<ChannelBindingDto> Channels) : IRequest<NotificationPreferenceDto>;

public sealed class ReplaceNotificationPreferencesValidator
    : AbstractValidator<ReplaceNotificationPreferencesCommand>
{
    public ReplaceNotificationPreferencesValidator()
    {
        RuleFor(x => x.Channels).NotNull();
        RuleForEach(x => x.Channels).ChildRules(c =>
        {
            c.RuleFor(b => b.Channel).IsInEnum();
            c.RuleFor(b => b.Address).NotEmpty().MaximumLength(FieldMaxLengths.ChannelBindingAddress);
            c.RuleFor(b => b.DailyCap).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class ReplaceNotificationPreferencesHandler
    : IRequestHandler<ReplaceNotificationPreferencesCommand, NotificationPreferenceDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public ReplaceNotificationPreferencesHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<NotificationPreferenceDto> Handle(
        ReplaceNotificationPreferencesCommand request,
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
        }
        else if (pref.OwnerId != currentUserId)
        {
            // Defense-in-depth: loaded entity must belong to current user.
            throw new Violet.Application.Exceptions.ForbiddenException(
                "Cannot modify another user's notification preferences.");
        }

        var keep = new HashSet<Channel>(request.Channels.Select(c => c.Channel));
        foreach (var existing in pref.ChannelBindings.ToList())
        {
            if (!keep.Contains(existing.Channel))
            {
                pref.Remove(existing.Channel);
            }
        }
        foreach (var binding in request.Channels)
        {
            pref.Upsert(
                binding.Channel,
                binding.IsEnabled,
                binding.Address,
                binding.QuietHoursStartLocal,
                binding.QuietHoursEndLocal,
                binding.DailyCap);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return GetNotificationPreferencesHandler.ToDto(pref);
    }
}

