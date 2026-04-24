using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;
using Violet.Domain.Todos;

namespace Violet.Application.Todos;

/// <summary>
/// Filterable + sortable + paged todo enumeration. Plan-007 T22.
/// </summary>
/// <remarks>
/// Enum values for <paramref name="Status"/>, <paramref name="DueOn"/>,
/// <paramref name="SortBy"/>, and <paramref name="SortDir"/> are parsed by the
/// endpoint layer before dispatch so unknown values surface as 400 at the
/// binding boundary (not 422 from this validator).
/// </remarks>
public sealed record GetTodosQuery(
    int Page = 1,
    int PageSize = 20,
    TodoStatusFilter Status = TodoStatusFilter.Active,
    Priority? Priority = null,
    Guid? ListId = null,
    Guid? GoalId = null,
    string? Search = null,
    DueOnFilter? DueOn = null,
    TodoSortBy SortBy = TodoSortBy.CreatedAt,
    SortDirection SortDir = SortDirection.Desc,
    /// <summary>When true, only todos with no list (inbox). Ignores <see cref="ListId"/>.</summary>
    bool UnlistedOnly = false) : IRequest<PagedTodosResult>;

public enum TodoStatusFilter { Active, Completed, All }

public enum DueOnFilter { Today, Overdue, ThisWeek, Upcoming }

public enum TodoSortBy { CreatedAt, DueDate, Priority, Title }

public enum SortDirection { Asc, Desc }

public sealed record PagedTodosResult(
    IReadOnlyList<TodoItemDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class GetTodosHandler : IRequestHandler<GetTodosQuery, PagedTodosResult>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public GetTodosHandler(IVioletDbContext db, ICurrentUser currentUser, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<PagedTodosResult> Handle(GetTodosQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        IQueryable<TodoItem> query = _db.TodoItems;

        query = request.Status switch
        {
            TodoStatusFilter.Active => query.Where(t => !t.IsCompleted),
            TodoStatusFilter.Completed => query.Where(t => t.IsCompleted),
            _ => query,
        };
        if (request.Priority is { } prio)
        {
            query = query.Where(t => t.Priority == prio);
        }
        if (request.UnlistedOnly)
        {
            query = query.Where(t => t.ListId == null);
        }
        else if (request.ListId is { } lid)
        {
            query = query.Where(t => t.ListId == lid);
        }
        if (request.GoalId is { } gid)
        {
            query = query.Where(t => t.GoalId == gid);
        }
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var needle = request.Search.Trim();
            query = query.Where(t => EF.Functions.Like(t.Title, $"%{needle}%"));
        }

        // User-timezone-resolved "today" is simplified to UTC-today here; the
        // TZ-aware version lands with plan-001's scheduler work. This keeps
        // Sprint-3 deterministic and testable with TestClock.
        var now = _clock.UtcNow;
        var todayStart = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
        var todayEnd = todayStart.AddDays(1);

        query = request.DueOn switch
        {
            DueOnFilter.Overdue => query.Where(t => t.DueDate != null && t.DueDate < todayStart),
            DueOnFilter.Today => query.Where(t => t.DueDate != null && t.DueDate >= todayStart && t.DueDate < todayEnd),
            DueOnFilter.ThisWeek => query.Where(t => t.DueDate != null && t.DueDate >= todayStart && t.DueDate < todayStart.AddDays(7)),
            DueOnFilter.Upcoming => query.Where(t => t.DueDate != null && t.DueDate >= todayEnd),
            _ => query,
        };

        query = (request.SortBy, request.SortDir) switch
        {
            (TodoSortBy.Title, SortDirection.Asc) => query.OrderBy(t => t.Title),
            (TodoSortBy.Title, SortDirection.Desc) => query.OrderByDescending(t => t.Title),
            (TodoSortBy.Priority, SortDirection.Asc) => query.OrderBy(t => t.Priority),
            (TodoSortBy.Priority, SortDirection.Desc) => query.OrderByDescending(t => t.Priority),
            (TodoSortBy.DueDate, SortDirection.Asc) => query.OrderBy(t => t.DueDate),
            (TodoSortBy.DueDate, SortDirection.Desc) => query.OrderByDescending(t => t.DueDate),
            (_, SortDirection.Asc) => query.OrderBy(t => t.CreatedAt),
            _ => query.OrderByDescending(t => t.CreatedAt),
        };

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TodoItemDto(
                t.Id, t.ListId, t.GoalId, t.Title, t.Description,
                t.IsCompleted, t.CompletedAt, t.Priority, t.DueDate,
                t.SortOrder, t.DeferralCount, t.LastNudgeReason,
                t.CreatedAt, t.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedTodosResult(items, total, page, pageSize);
    }
}
