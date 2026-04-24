using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Domain.Scheduling;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Hangfire-backed <see cref="INotificationScheduler"/>. Plan-002 T19.
/// </summary>
/// <remarks>
/// Persists a <see cref="ScheduledJob"/> aggregate via the application
/// DbContext (so the global query filter pins the row to the user) then
/// schedules a Hangfire delayed job that calls
/// <see cref="NotificationJob.RunAsync"/> with the persisted id at the
/// requested instant.
/// </remarks>
public sealed class HangfireNotificationScheduler : INotificationScheduler
{
    private readonly IVioletDbContext _db;
    private readonly IBackgroundJobClient _backgroundJobs;

    public HangfireNotificationScheduler(
        IVioletDbContext db,
        IBackgroundJobClient backgroundJobs)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _backgroundJobs = backgroundJobs ?? throw new ArgumentNullException(nameof(backgroundJobs));
    }

    public async Task<Guid> ScheduleAsync(
        Guid userId,
        Channel channel,
        string templateId,
        IReadOnlyDictionary<string, string> templateData,
        DateTimeOffset at,
        ScheduledJobType jobType = ScheduledJobType.SendReminder,
        Guid? relatedEntityId = null,
        CancellationToken ct = default)
    {
        var dataJson = JsonSerializer.Serialize(templateData ?? new Dictionary<string, string>());
        var row = ScheduledJob.CreateNotification(
            ownerId: userId,
            jobType: jobType,
            scheduledForUtc: at.UtcDateTime,
            channel: channel,
            templateId: templateId,
            templateDataJson: dataJson,
            relatedEntityId: relatedEntityId);

        _db.ScheduledJobs.Add(row);
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);

        var hangfireId = _backgroundJobs.Schedule<NotificationJob>(j => j.RunAsync(row.Id), at);
        row.AttachHangfireJob(hangfireId);
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
        return row.Id;
    }

    public async Task CancelAsync(Guid scheduledJobId, CancellationToken ct = default)
    {
        var row = await _db.ScheduledJobs
            .SingleOrDefaultAsync(j => j.Id == scheduledJobId, ct)
            .ConfigureAwait(false);
        if (row is null)
        {
            return;
        }
        if (!string.IsNullOrWhiteSpace(row.HangfireJobId))
        {
            _backgroundJobs.Delete(row.HangfireJobId);
        }
        row.MarkCancelled();
        await _db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
}
