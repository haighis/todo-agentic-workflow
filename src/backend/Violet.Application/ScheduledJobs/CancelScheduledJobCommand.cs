using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Enums;

namespace Violet.Application.ScheduledJobs;

/// <summary>
/// Cancels a queued scheduled job. Unknown id or a job that is already in a
/// terminal/cancelled state → <see cref="NotFoundException"/> → 404.
/// Plan-007 T31.
/// </summary>
public sealed record CancelScheduledJobCommand(Guid Id) : IRequest;

public sealed class CancelScheduledJobHandler : IRequestHandler<CancelScheduledJobCommand>
{
    private readonly IVioletDbContext _db;

    public CancelScheduledJobHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task Handle(CancelScheduledJobCommand request, CancellationToken cancellationToken)
    {
        var job = await _db.ScheduledJobs.SingleOrDefaultAsync(j => j.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (job is null)
        {
            throw new NotFoundException("ScheduledJob", request.Id);
        }
        if (job.Status == ScheduledJobStatus.Cancelled
            || job.Status == ScheduledJobStatus.Succeeded
            || job.Status == ScheduledJobStatus.Failed)
        {
            // ADR: "already-cancelled surfaces as NotFoundException".
            throw new NotFoundException("ScheduledJob", request.Id);
        }

        job.MarkCancelled();
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
