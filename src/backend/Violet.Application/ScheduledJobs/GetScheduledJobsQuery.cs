using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;

namespace Violet.Application.ScheduledJobs;

/// <summary>Paged list of the current user's scheduled jobs. Plan-007 T31.</summary>
public sealed record GetScheduledJobsQuery(int Page = 1, int PageSize = 20) : IRequest<PagedScheduledJobsResult>;

public sealed record PagedScheduledJobsResult(
    IReadOnlyList<ScheduledJobDto> Items,
    int TotalCount,
    int Page,
    int PageSize);

public sealed class GetScheduledJobsHandler : IRequestHandler<GetScheduledJobsQuery, PagedScheduledJobsResult>
{
    private readonly IVioletDbContext _db;

    public GetScheduledJobsHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<PagedScheduledJobsResult> Handle(
        GetScheduledJobsQuery request,
        CancellationToken cancellationToken)
    {
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var total = await _db.ScheduledJobs.CountAsync(cancellationToken).ConfigureAwait(false);
        var items = await _db.ScheduledJobs
            .OrderBy(j => j.ScheduledFor)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(j => new ScheduledJobDto(
                j.Id, j.JobType, j.ScheduledFor, j.Status,
                j.HangfireJobId, j.RelatedEntityId,
                j.CreatedAt, j.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedScheduledJobsResult(items, total, page, pageSize);
    }
}
