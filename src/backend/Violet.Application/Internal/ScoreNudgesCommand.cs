using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Internal;

/// <summary>
/// Sidecar command — commit the agent's computed nudge reasons onto the
/// affected <c>TodoItem</c> rows. Plan-007 T29d.
/// </summary>
/// <remarks>
/// Every todo id the agent references must belong to the acting user; one
/// cross-tenant id in the batch fails the whole command with
/// <see cref="ForbiddenException"/> (no partial writes). The agent's
/// scoring model is opaque to this handler — we just store the reason.
/// </remarks>
public sealed record ScoreNudgesCommand(IReadOnlyList<NudgeScoreEntry> Scores) : IRequest<Unit>;

public sealed record NudgeScoreEntry(Guid TodoId, string? Reason);

public sealed class ScoreNudgesHandler : IRequestHandler<ScoreNudgesCommand, Unit>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public ScoreNudgesHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<Unit> Handle(ScoreNudgesCommand request, CancellationToken cancellationToken)
    {
        if (request.Scores.Count == 0)
        {
            return Unit.Value;
        }

        var ids = request.Scores.Select(s => s.TodoId).Distinct().ToList();
        var todos = await _db.TodoItems
            .IgnoreQueryFilters()
            .Where(t => ids.Contains(t.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Ownership enforcement — one cross-tenant id poisons the whole batch.
        if (todos.Any(t => t.OwnerId != _currentUser.Id))
        {
            throw new ForbiddenException(
                "One or more todos do not belong to the acting user.");
        }

        foreach (var entry in request.Scores)
        {
            var todo = todos.FirstOrDefault(t => t.Id == entry.TodoId);
            todo?.SetNudgeReason(entry.Reason);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Unit.Value;
    }
}

