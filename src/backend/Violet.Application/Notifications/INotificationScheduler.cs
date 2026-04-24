using Violet.Domain.Enums;
using Violet.Domain.Scheduling;

namespace Violet.Application.Notifications;

/// <summary>
/// Schedules a future notification dispatch. Plan-002 T19.
/// </summary>
/// <remarks>
/// Wraps two side-effects:
/// <list type="number">
///   <item>Persist a <see cref="ScheduledJob"/> mirror row owned by the user.</item>
///   <item>Enqueue a Hangfire delayed job that calls into the dispatcher
///         pipeline at the requested instant.</item>
/// </list>
/// Both side-effects share the same <see cref="ScheduledJob.Id"/>; the
/// Hangfire job receives the id and looks the row up on execution.
/// </remarks>
public interface INotificationScheduler
{
    /// <summary>Schedule a notification for the supplied user/channel/template.</summary>
    Task<Guid> ScheduleAsync(
        Guid userId,
        Channel channel,
        string templateId,
        IReadOnlyDictionary<string, string> templateData,
        DateTimeOffset at,
        ScheduledJobType jobType = ScheduledJobType.SendReminder,
        Guid? relatedEntityId = null,
        CancellationToken ct = default);

    /// <summary>Cancel a scheduled job by id (both the row and the Hangfire entry).</summary>
    Task CancelAsync(Guid scheduledJobId, CancellationToken ct = default);
}
