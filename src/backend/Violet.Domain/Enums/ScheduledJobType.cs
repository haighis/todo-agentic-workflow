namespace Violet.Domain.Enums;

/// <summary>The kind of background work a <c>ScheduledJob</c> row points at (ADR-005).</summary>
public enum ScheduledJobType
{
    SendReminder = 0,
    WeeklyReview = 1,
    StaleTaskNudge = 2,
    DeferredTaskNudge = 3,
    PruneConversations = 4,
}
