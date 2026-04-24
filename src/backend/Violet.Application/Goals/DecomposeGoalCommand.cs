using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Abstractions;

namespace Violet.Application.Goals;

/// <summary>
/// Triggers agent decomposition of a goal into child todos. Plan-007 T25.
/// </summary>
/// <remarks>
/// TODO(plan-001): real decomposition is the agent sidecar's responsibility —
/// either this endpoint calls the sidecar over HTTP or the sidecar uses a
/// tool-callback registered here. For Sprint 3 the handler simply records
/// the decomposition attempt via <c>Goal.RecordDecomposition</c> and returns
/// the goal DTO with an empty <c>decomposedTodoIds</c> list.
/// </remarks>
public sealed record DecomposeGoalCommand(Guid Id) : IRequest<GoalDto>;

public sealed class DecomposeGoalHandler : IRequestHandler<DecomposeGoalCommand, GoalDto>
{
    private readonly IVioletDbContext _db;
    private readonly IClock _clock;

    public DecomposeGoalHandler(IVioletDbContext db, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<GoalDto> Handle(DecomposeGoalCommand request, CancellationToken cancellationToken)
    {
        var goal = await _db.Goals.SingleOrDefaultAsync(g => g.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (goal is null)
        {
            throw new NotFoundException("Goal", request.Id);
        }

        // TODO(plan-001): replace with a call into the agent sidecar. The
        // sidecar will return the set of proposed todos; we then persist them
        // via TodoItem.Create with GoalId = goal.Id before returning.
        goal.RecordDecomposition(_clock.UtcNow);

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
