using Violet.Domain.Enums;

namespace Violet.Application.Goals;

/// <summary>Wire shape for a goal. Plan-007 T25.</summary>
public sealed record GoalDto(
    Guid Id,
    string Title,
    string? Description,
    DateTime? TargetDate,
    GoalStatus Status,
    DateTime? LastDecomposedAt,
    IReadOnlyList<Guid> DecomposedTodoIds,
    DateTime CreatedAt,
    DateTime UpdatedAt);
