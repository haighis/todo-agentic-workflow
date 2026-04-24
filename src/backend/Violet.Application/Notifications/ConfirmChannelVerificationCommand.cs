using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;

namespace Violet.Application.Notifications;

/// <summary>
/// Confirms a previously started verification. Plan-002 T28.
/// </summary>
/// <remarks>
/// Enforces a 5-attempt sliding-window cap per user/channel
/// (<see cref="IVerificationAttemptLimiter"/>) <em>before</em> comparing the
/// supplied code against the hash — so rejecting caps never leak the code's
/// validity. On success the matching <see cref="ChannelBinding.Address"/> is
/// updated and <see cref="ChannelBinding.SetEnabled"/>=true.
/// </remarks>
public sealed record ConfirmChannelVerificationCommand(Channel Channel, string Address, string Code)
    : IRequest<ConfirmChannelVerificationResult>;

public enum ConfirmChannelVerificationOutcome
{
    Verified = 0,
    /// <summary>No live code was found (not started, or already consumed).</summary>
    NotFound = 1,
    /// <summary>Code was found but is past its TTL.</summary>
    Expired = 2,
    /// <summary>Code did not match — attempts counter bumped.</summary>
    Mismatch = 3,
    /// <summary>Sliding-window attempt cap is exhausted for this user + channel.</summary>
    RateLimited = 4,
}

public sealed record ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome Outcome);

public sealed class ConfirmChannelVerificationValidator
    : AbstractValidator<ConfirmChannelVerificationCommand>
{
    public ConfirmChannelVerificationValidator()
    {
        RuleFor(x => x.Channel).IsInEnum();
        RuleFor(x => x.Address).NotEmpty().MaximumLength(FieldMaxLengths.VerificationCodeAddress);
        RuleFor(x => x.Code).NotEmpty().Length(6);
    }
}

public sealed class ConfirmChannelVerificationHandler
    : IRequestHandler<ConfirmChannelVerificationCommand, ConfirmChannelVerificationResult>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IVerificationAttemptLimiter _limiter;
    private readonly ILogger<ConfirmChannelVerificationHandler> _logger;

    public ConfirmChannelVerificationHandler(
        IVioletDbContext db,
        ICurrentUser currentUser,
        IClock clock,
        IVerificationAttemptLimiter limiter,
        ILogger<ConfirmChannelVerificationHandler> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _limiter = limiter ?? throw new ArgumentNullException(nameof(limiter));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ConfirmChannelVerificationResult> Handle(
        ConfirmChannelVerificationCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.UtcNow;
        if (!_limiter.TryConsume(_currentUser.Id, request.Channel, now))
        {
            _logger.LogInformation(
                "Verification confirm rate-limited for user {UserId} channel {Channel}.",
                _currentUser.Id, request.Channel);
            return new ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome.RateLimited);
        }

        var code = await _db.VerificationCodes
            .Where(v => v.Channel == request.Channel
                        && v.Address == request.Address
                        && !v.IsConsumed)
            .OrderByDescending(v => v.ExpiresUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (code is null)
        {
            return new ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome.NotFound);
        }
        if (now >= code.ExpiresUtc)
        {
            return new ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome.Expired);
        }

        var candidate = StartChannelVerificationHandler.HashCode(request.Code);
        if (!code.TryConfirm(candidate, now))
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome.Mismatch);
        }

        // Confirm OK — enable the binding + stamp its address.
        var pref = await _db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        pref ??= NotificationPreference.Create(_currentUser.Id);
        if (pref.Id == Guid.Empty)
        {
            _db.NotificationPreferences.Add(pref);
        }
        var binding = pref.FindBinding(request.Channel);
        if (binding is null)
        {
            pref.Upsert(request.Channel, isEnabled: true, address: request.Address,
                quietHoursStartLocal: null, quietHoursEndLocal: null, dailyCap: 0);
        }
        else
        {
            binding.SetAddress(request.Address);
            binding.SetEnabled(true);
        }

        _db.NotificationAuditEntries.Add(NotificationAuditEntry.Record(
            ownerId: _currentUser.Id,
            channel: request.Channel,
            eventType: "VerificationConfirmed",
            source: "verify-endpoint",
            detail: null,
            occurredUtc: now));

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ConfirmChannelVerificationResult(ConfirmChannelVerificationOutcome.Verified);
    }
}
