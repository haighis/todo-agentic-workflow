using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;

namespace Violet.Application.Goals;

/// <summary>Paged enumeration of the current user's goals. Plan-007 T25.</summary>
public sealed record GetGoalsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null) : IRequest<PagedGoalsResult>;

public sealed record PagedGoalsResult(
    IReadOnlyList<GoalDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class GetGoalsHandler : IRequestHandler<GetGoalsQuery, PagedGoalsResult>
{
    private readonly IVioletDbContext _db;

    public GetGoalsHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<PagedGoalsResult> Handle(GetGoalsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = _db.Goals.AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var needle = request.Search.Trim();
            query = query.Where(g => EF.Functions.Like(g.Title, $"%{needle}%"));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var goals = await query
            .OrderByDescending(g => g.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(g => new
            {
                g.Id, g.Title, g.Description, g.TargetDate, g.Status, g.LastDecomposedAt,
                g.CreatedAt, g.UpdatedAt,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // For list shape, decomposedTodoIds is omitted (empty) — the GetById
        // handler fills it in. Emit as empty array for schema stability.
        var items = goals
            .Select(g => new GoalDto(
                g.Id, g.Title, g.Description, g.TargetDate, g.Status, g.LastDecomposedAt,
                Array.Empty<Guid>(), g.CreatedAt, g.UpdatedAt))
            .ToList();

        return new PagedGoalsResult(items, total, page, pageSize);
    }
}
