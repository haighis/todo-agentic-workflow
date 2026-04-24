using Violet.Domain.Enums;

namespace Violet.Application.Conversations;

/// <summary>Minimal summary for list views. Plan-007 T27.</summary>
public sealed record ConversationSummaryDto(
    Guid Id,
    ConversationType Type,
    DateTime LastMessageAt,
    int MessageCount,
    string? Preview);

/// <summary>Full conversation + messages for detail view. Plan-007 T27.</summary>
public sealed record ConversationDto(
    Guid Id,
    ConversationType Type,
    DateTime StartedAt,
    DateTime LastMessageAt,
    IReadOnlyList<MessageDto> Messages);

/// <summary>Wire shape for a message on the public conversation endpoints. Plan-007 T27.</summary>
public sealed record MessageDto(
    Guid Id,
    MessageRole Role,
    string Content,
    int TokensIn,
    int TokensOut,
    string? ToolCallsJson,
    DateTime CreatedAt);
