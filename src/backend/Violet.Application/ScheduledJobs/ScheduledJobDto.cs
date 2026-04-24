using Violet.Domain.Enums;

namespace Violet.Application.ScheduledJobs;

/// <summary>Wire shape for <c>ScheduledJob</c> reads. Plan-007 T31.</summary>
public sealed record ScheduledJobDto(
    Guid Id,
    ScheduledJobType JobType,
    DateTime ScheduledFor,
    ScheduledJobStatus Status,
    string? HangfireJobId,
    Guid? RelatedEntityId,
    DateTime CreatedAt,
    DateTime UpdatedAt);
