namespace Violet.Domain.Enums;

/// <summary>Role attached to a conversation <c>Message</c> (ADR-005 enum table).</summary>
public enum MessageRole
{
    User = 0,
    Assistant = 1,
    Tool = 2,
    System = 3,
}
