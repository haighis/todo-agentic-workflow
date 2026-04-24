using Violet.Domain.Enums;

namespace Violet.Application.Todos;

/// <summary>
/// Wire shape for a <c>TodoItem</c>. Plan-007 T22.
/// </summary>
public sealed record TodoItemDto(
    Guid Id,
    Guid? ListId,
    Guid? GoalId,
    string Title,
    string? Description,
    bool IsCompleted,
    DateTime? CompletedAt,
    Priority Priority,
    DateTime? DueDate,
    int SortOrder,
    int DeferralCount,
    string? LastNudgeReason,
    DateTime CreatedAt,
    DateTime UpdatedAt);
