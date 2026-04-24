using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Common;

namespace Violet.Application.Me;

/// <summary>
/// Partial-update command for <c>PATCH /api/v1/me</c>. Both fields are
/// optional; the validator requires at least one to be supplied. IANA TZ
/// is validated via <see cref="TimeZoneInfo.FindSystemTimeZoneById(string)"/>.
/// Plan-007 T20.
/// </summary>
public sealed record UpdateCurrentUserCommand(
    string? DisplayName,
    string? IanaTimeZone) : IRequest<UserProfileDto>;

public sealed class UpdateCurrentUserValidator : AbstractValidator<UpdateCurrentUserCommand>
{
    public UpdateCurrentUserValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.DisplayName) || !string.IsNullOrWhiteSpace(x.IanaTimeZone))
            .WithName("body")
            .WithMessage("At least one of displayName or ianaTimeZone must be supplied.");

        When(x => !string.IsNullOrWhiteSpace(x.DisplayName), () =>
        {
            RuleFor(x => x.DisplayName!)
                .MaximumLength(FieldMaxLengths.UserDisplayName)
                .WithName("displayName");
        });

        When(x => !string.IsNullOrWhiteSpace(x.IanaTimeZone), () =>
        {
            RuleFor(x => x.IanaTimeZone!)
                .MaximumLength(FieldMaxLengths.UserIanaTimeZone)
                .Must(IsValidIanaTimeZone)
                .WithMessage("IANA time zone is not recognised.")
                .WithName("ianaTimeZone");
        });
    }

    private static bool IsValidIanaTimeZone(string tz)
    {
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(tz);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}

public sealed class UpdateCurrentUserHandler : IRequestHandler<UpdateCurrentUserCommand, UserProfileDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public UpdateCurrentUserHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<UserProfileDto> Handle(UpdateCurrentUserCommand request, CancellationToken cancellationToken)
    {
        var id = _currentUser.Id;
        var user = await _db.Users
            .SingleOrDefaultAsync(u => u.Id == id, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            throw new NotFoundException("User", id);
        }

        var displayName = !string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.DisplayName.Trim()
            : user.DisplayName;
        var tz = !string.IsNullOrWhiteSpace(request.IanaTimeZone)
            ? request.IanaTimeZone.Trim()
            : user.IanaTimeZone;

        user.UpdateProfile(displayName, user.Email, tz);

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new UserProfileDto(user.Id, user.Email, user.DisplayName, user.IanaTimeZone);
    }
}
