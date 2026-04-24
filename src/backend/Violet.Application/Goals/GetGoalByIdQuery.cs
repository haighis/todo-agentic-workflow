using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Goals;

/// <summary>
/// Loads a single goal plus the ids of decomposed todo children. Plan-007 T25.
/// Per the cross-aggregate rule, children are fetched as a separate query
/// against <c>TodoItems.Where(t =&gt; t.GoalId == goalId)</c>.
/// </summary>
public sealed record GetGoalByIdQuery(Guid Id) : IRequest<GoalDto>;

public sealed class GetGoalByIdHandler : IRequestHandler<GetGoalByIdQuery, GoalDto>
{
    private readonly IVioletDbContext _db;

    public GetGoalByIdHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<GoalDto> Handle(GetGoalByIdQuery request, CancellationToken cancellationToken)
    {
        var goal = await _db.Goals
            .Where(g => g.Id == request.Id)
            .Select(g => new
            {
                g.Id, g.Title, g.Description, g.TargetDate, g.Status, g.LastDecomposedAt,
                g.CreatedAt, g.UpdatedAt,
            })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (goal is null)
        {
            throw new NotFoundException("Goal", request.Id);
        }

        var decomposed = await _db.TodoItems
            .Where(t => t.GoalId == request.Id)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new GoalDto(
            goal.Id, goal.Title, goal.Description, goal.TargetDate, goal.Status, goal.LastDecomposedAt,
            decomposed, goal.CreatedAt, goal.UpdatedAt);
    }
}
