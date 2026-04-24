using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Scheduling;

/// <summary>
/// User-facing mirror row for a background job tracked by Hangfire. Exists so
/// users can inspect their own queued work without reading Hangfire's tables
/// directly. Owns its Hangfire job id string and a lifecycle status.
/// </summary>
public sealed class ScheduledJob : Entity, IOwnedByUser
{
    private ScheduledJob()
    {
    }

    private ScheduledJob(
        Guid ownerId,
        ScheduledJobType jobType,
        DateTime scheduledForUtc,
        Guid? relatedEntityId)
    {
        OwnerId = ownerId;
        JobType = jobType;
        ScheduledFor = scheduledForUtc;
        RelatedEntityId = relatedEntityId;
        Status = ScheduledJobStatus.Pending;
    }

    public Guid OwnerId { get; private set; }

    /// <summary>
    /// Hangfire-assigned job id, or null while the row is queued locally but
    /// not yet enqueued with Hangfire.
    /// </summary>
    public string? HangfireJobId { get; private set; }

    public ScheduledJobType JobType { get; private set; }

    public DateTime ScheduledFor { get; private set; }

    public ScheduledJobStatus Status { get; private set; }

    /// <summary>Optional pointer to the entity this job operates on (e.g. TodoItem).</summary>
    public Guid? RelatedEntityId { get; private set; }

    /// <summary>
    /// Channel for the notification this job will dispatch (plan-002 T19/T21).
    /// Defaults to <see cref="Channel.None"/> for non-notification jobs (e.g.
    /// PruneConversations) so the column has a non-null value at the database.
    /// </summary>
    public Channel Channel { get; private set; }

    /// <summary>Notification template id; empty for non-notification jobs.</summary>
    public string TemplateId { get; private set; } = string.Empty;

    /// <summary>JSON-encoded template data dictionary; empty object for non-notification jobs.</summary>
    public string TemplateDataJson { get; private set; } = "{}";

    public static ScheduledJob Create(
        Guid ownerId,
        ScheduledJobType jobType,
        DateTime scheduledForUtc,
        Guid? relatedEntityId = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new ScheduledJob(ownerId, jobType, scheduledForUtc, relatedEntityId);
    }

    /// <summary>
    /// Factory used by the notification scheduler. Validates that
    /// <paramref name="templateId"/> is non-empty so callers cannot accidentally
    /// schedule a "send" with no payload.
    /// </summary>
    public static ScheduledJob CreateNotification(
        Guid ownerId,
        ScheduledJobType jobType,
        DateTime scheduledForUtc,
        Channel channel,
        string templateId,
        string templateDataJson,
        Guid? relatedEntityId = null)
    {
        if (string.IsNullOrWhiteSpace(templateId))
        {
            throw new ArgumentException("Template id is required.", nameof(templateId));
        }
        var job = Create(ownerId, jobType, scheduledForUtc, relatedEntityId);
        job.Channel = channel;
        job.TemplateId = templateId;
        job.TemplateDataJson = string.IsNullOrWhiteSpace(templateDataJson) ? "{}" : templateDataJson;
        return job;
    }

    /// <summary>Sets the Hangfire job id once Hangfire has accepted the job.</summary>
    public void AttachHangfireJob(string hangfireJobId)
    {
        if (string.IsNullOrWhiteSpace(hangfireJobId))
        {
            throw new ArgumentException("Hangfire job id is required.", nameof(hangfireJobId));
        }
        HangfireJobId = hangfireJobId;
    }

    public void MarkRunning()
    {
        if (Status is not ScheduledJobStatus.Pending)
        {
            throw new InvalidOperationException(
                $"Only pending jobs may transition to Running (current status: {Status}).");
        }
        Status = ScheduledJobStatus.Running;
    }

    public void MarkSucceeded()
    {
        if (Status is not ScheduledJobStatus.Running and not ScheduledJobStatus.Pending)
        {
            throw new InvalidOperationException(
                $"Only pending/running jobs may transition to Succeeded (current status: {Status}).");
        }
        Status = ScheduledJobStatus.Succeeded;
    }

    public void MarkFailed()
    {
        if (Status is ScheduledJobStatus.Succeeded or ScheduledJobStatus.Cancelled)
        {
            throw new InvalidOperationException(
                $"Cannot transition from terminal status {Status} to Failed.");
        }
        Status = ScheduledJobStatus.Failed;
    }

    public void MarkCancelled()
    {
        if (Status is ScheduledJobStatus.Succeeded or ScheduledJobStatus.Failed)
        {
            throw new InvalidOperationException(
                $"Cannot transition from terminal status {Status} to Cancelled.");
        }
        Status = ScheduledJobStatus.Cancelled;
    }
}
