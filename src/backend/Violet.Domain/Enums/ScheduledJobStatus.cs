namespace Violet.Domain.Enums;

/// <summary>Lifecycle state of a <c>ScheduledJob</c> mirror row (ADR-005).</summary>
public enum ScheduledJobStatus
{
    Pending = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    Cancelled = 4,
}
