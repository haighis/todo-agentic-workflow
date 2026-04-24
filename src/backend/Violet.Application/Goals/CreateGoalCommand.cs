using FluentValidation;
using MediatR;
using Violet.Application.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Goals;

namespace Violet.Application.Goals;

/// <summary>Creates a goal owned by the current user. Plan-007 T25.</summary>
public sealed record CreateGoalCommand(
    string Title,
    string? Description,
    DateTime? TargetDate) : IRequest<GoalDto>;

public sealed class CreateGoalValidator : AbstractValidator<CreateGoalCommand>
{
    public CreateGoalValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(FieldMaxLengths.GoalTitle);
        RuleFor(x => x.Description).MaximumLength(FieldMaxLengths.GoalDescription);
    }
}

public sealed class CreateGoalHandler : IRequestHandler<CreateGoalCommand, GoalDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public CreateGoalHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<GoalDto> Handle(CreateGoalCommand request, CancellationToken cancellationToken)
    {
        var goal = Goal.Create(
            _currentUser.Id,
            request.Title.Trim(),
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            request.TargetDate is null ? null : DateTime.SpecifyKind(request.TargetDate.Value, DateTimeKind.Utc));

        _db.Goals.Add(goal);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new GoalDto(
            goal.Id, goal.Title, goal.Description, goal.TargetDate, goal.Status, goal.LastDecomposedAt,
            Array.Empty<Guid>(), goal.CreatedAt, goal.UpdatedAt);
    }
}
