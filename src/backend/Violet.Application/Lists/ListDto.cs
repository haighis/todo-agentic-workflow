namespace Violet.Application.Lists;

/// <summary>
/// Wire shape for <c>TodoList</c> reads. Plan-007 T21.
/// </summary>
public sealed record ListDto(
    Guid Id,
    string Name,
    string? Description,
    string? ColorHex,
    DateTime CreatedAt,
    DateTime UpdatedAt);
