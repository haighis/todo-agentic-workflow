using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;

namespace Violet.Application.Lists;

/// <summary>
/// Paged enumeration of the current user's <c>TodoList</c>s.
/// Filter: <paramref name="Search"/> substring-matches <c>Name</c>.
/// Plan-007 T21.
/// </summary>
public sealed record GetListsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null) : IRequest<PagedListsResult>;

/// <summary>Return envelope — items + total count for the header + envelope.</summary>
public sealed record PagedListsResult(IReadOnlyList<ListDto> Items, int TotalCount, int Page, int PageSize);

public sealed class GetListsHandler : IRequestHandler<GetListsQuery, PagedListsResult>
{
    private readonly IVioletDbContext _db;

    public GetListsHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<PagedListsResult> Handle(GetListsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = _db.TodoLists.AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var needle = request.Search.Trim();
            query = query.Where(l => EF.Functions.Like(l.Name, $"%{needle}%"));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .OrderBy(l => l.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new ListDto(l.Id, l.Name, l.Description, l.ColorHex, l.CreatedAt, l.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedListsResult(items, total, page, pageSize);
    }
}
