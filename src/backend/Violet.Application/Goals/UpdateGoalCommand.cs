using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Common;

namespace Violet.Application.Goals;

/// <summary>Partial update for a goal. Plan-007 T25.</summary>
public sealed record UpdateGoalCommand(
    Guid Id,
    string? Title = null,
    string? Description = null,
    bool ClearDescription = false,
    DateTime? TargetDate = null,
    bool ClearTargetDate = false) : IRequest<GoalDto>;

public sealed class UpdateGoalValidator : AbstractValidator<UpdateGoalCommand>
{
    public UpdateGoalValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        When(x => x.Title is not null, () =>
        {
            RuleFor(x => x.Title!).NotEmpty().MaximumLength(FieldMaxLengths.GoalTitle);
        });
        When(x => x.Description is not null && !x.ClearDescription, () =>
        {
            RuleFor(x => x.Description!).MaximumLength(FieldMaxLengths.GoalDescription);
        });
    }
}

public sealed class UpdateGoalHandler : IRequestHandler<UpdateGoalCommand, GoalDto>
{
    private readonly IVioletDbContext _db;

    public UpdateGoalHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<GoalDto> Handle(UpdateGoalCommand request, CancellationToken cancellationToken)
    {
        var goal = await _db.Goals.SingleOrDefaultAsync(g => g.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (goal is null)
        {
            throw new NotFoundException("Goal", request.Id);
        }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            goal.Rename(request.Title.Trim());
        }
        if (request.ClearDescription)
        {
            goal.UpdateDescription(null);
        }
        else if (request.Description is not null)
        {
            goal.UpdateDescription(request.Description.Trim());
        }
        if (request.ClearTargetDate)
        {
            goal.SetTargetDate(null);
        }
        else if (request.TargetDate is { } td)
        {
            goal.SetTargetDate(DateTime.SpecifyKind(td, DateTimeKind.Utc));
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var decomposed = await _db.TodoItems
            .Where(t => t.GoalId == goal.Id)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new GoalDto(
            goal.Id, goal.Title, goal.Description, goal.TargetDate, goal.Status, goal.LastDecomposedAt,
            decomposed, goal.CreatedAt, goal.UpdatedAt);
    }
}
