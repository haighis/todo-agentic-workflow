using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Todos;
using Violet.Domain.Abstractions;

namespace Violet.Application.Today;

/// <summary>
/// Aggregated "today" view for <c>GET /api/v1/today</c>. Plan-007 T26.
/// </summary>
public sealed record GetTodayViewQuery : IRequest<TodayViewDto>;

/// <summary>Return envelope — three fixed buckets, no pagination.</summary>
public sealed record TodayViewDto(
    IReadOnlyList<TodoItemDto> Overdue,
    IReadOnlyList<TodoItemDto> DueToday,
    IReadOnlyList<TodoItemDto> Suggestions);

public sealed class GetTodayViewHandler : IRequestHandler<GetTodayViewQuery, TodayViewDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public GetTodayViewHandler(IVioletDbContext db, ICurrentUser currentUser, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<TodayViewDto> Handle(GetTodayViewQuery request, CancellationToken cancellationToken)
    {
        // Resolve "today" in the user's local timezone. Fallback to UTC when
        // the caller has not completed profile capture.
        var tz = TryLoadTimeZone(_currentUser.IanaTimeZone);
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, tz);
        var startLocal = new DateTime(nowLocal.Year, nowLocal.Month, nowLocal.Day, 0, 0, 0, DateTimeKind.Unspecified);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal, tz);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal.AddDays(1), tz);

        var overdue = await _db.TodoItems
            .Where(t => !t.IsCompleted && t.DueDate != null && t.DueDate < startUtc)
            .OrderBy(t => t.DueDate)
            .Select(t => new TodoItemDto(
                t.Id, t.ListId, t.GoalId, t.Title, t.Description,
                t.IsCompleted, t.CompletedAt, t.Priority, t.DueDate,
                t.SortOrder, t.DeferralCount, t.LastNudgeReason,
                t.CreatedAt, t.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var dueToday = await _db.TodoItems
            .Where(t => !t.IsCompleted && t.DueDate != null && t.DueDate >= startUtc && t.DueDate < endUtc)
            .OrderBy(t => t.DueDate)
            .Select(t => new TodoItemDto(
                t.Id, t.ListId, t.GoalId, t.Title, t.Description,
                t.IsCompleted, t.CompletedAt, t.Priority, t.DueDate,
                t.SortOrder, t.DeferralCount, t.LastNudgeReason,
                t.CreatedAt, t.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // TODO(plan-001): suggestions are populated by the Haiku-scored nudge
        // engine in the agent sidecar; Sprint 3 returns an empty list.
        var suggestions = Array.Empty<TodoItemDto>();

        return new TodayViewDto(overdue, dueToday, suggestions);
    }

    private static TimeZoneInfo TryLoadTimeZone(string tzId)
    {
        if (string.IsNullOrWhiteSpace(tzId))
        {
            return TimeZoneInfo.Utc;
        }
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(tzId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
