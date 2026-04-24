using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Domain.Scheduling;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Hangfire job entry point for a scheduled notification dispatch. Plan-002 T20.
/// </summary>
/// <remarks>
/// Hangfire serialises the method signature as Type+Method+Args; the method
/// must be public and the type resolvable from <c>JobActivator</c>'s service
/// provider. We hold a tiny dependency surface (DbContext + MediatR) so the
/// job can run inside a one-shot DI scope.
/// </remarks>
public sealed class NotificationJob
{
    private readonly IVioletDbContext _db;
    private readonly ISender _sender;
    private readonly IUserImpersonationScope _impersonation;
    private readonly ILogger<NotificationJob> _logger;

    public NotificationJob(
        IVioletDbContext db,
        ISender sender,
        IUserImpersonationScope impersonation,
        ILogger<NotificationJob> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _impersonation = impersonation ?? throw new ArgumentNullException(nameof(impersonation));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Hangfire-invokable entry point.</summary>
    public async Task RunAsync(Guid scheduledJobId)
    {
        // Two-phase load:
        //  1) Look up the row with NO impersonation (the global query filter
        //     would hide it because no user is bound to the background scope);
        //     we use IgnoreQueryFilters here, then jump into the user's scope
        //     for the rest of the work so the dispatcher's preference + cap +
        //     audit writes all stamp the correct OwnerId.
        var job = await ((DbSet<ScheduledJob>)_db.ScheduledJobs)
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(j => j.Id == scheduledJobId)
            .ConfigureAwait(false);
        if (job is null)
        {
            _logger.LogWarning("NotificationJob: scheduled job {Id} no longer exists.", scheduledJobId);
            return;
        }

        if (job.Status is ScheduledJobStatus.Cancelled or ScheduledJobStatus.Succeeded or ScheduledJobStatus.Failed)
        {
            _logger.LogInformation(
                "NotificationJob: skipping {Id} in terminal state {Status}.", scheduledJobId, job.Status);
            return;
        }

        using var _ = _impersonation.Impersonate(job.OwnerId);

        try
        {
            job.MarkRunning();
            await _db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            // The state transition failed — likely because another worker
            // raced us. Bail rather than double-dispatch.
            _logger.LogWarning(ex,
                "NotificationJob: could not transition {Id} to Running.", scheduledJobId);
            return;
        }

        var data = string.IsNullOrWhiteSpace(job.TemplateDataJson)
            ? new Dictionary<string, string>()
            : (JsonSerializer.Deserialize<Dictionary<string, string>>(job.TemplateDataJson)
                ?? new Dictionary<string, string>());

        var outcome = await _sender.Send(new DispatchNotificationCommand(
                job.OwnerId, job.Channel, job.TemplateId, data))
            .ConfigureAwait(false);

        switch (outcome.Kind)
        {
            case DispatchOutcomeKind.Sent:
            case DispatchOutcomeKind.SkippedDisabled:
            case DispatchOutcomeKind.SkippedCap:
            case DispatchOutcomeKind.Deferred:
                job.MarkSucceeded();
                break;
            default:
                job.MarkFailed();
                break;
        }
        await _db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
