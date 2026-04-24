using Violet.Domain.Enums;

namespace Violet.Domain.Conversations;

/// <summary>
/// A single turn inside a <see cref="Conversation"/>. Created via
/// <see cref="Conversation.AppendMessage"/> — never instantiated directly by
/// callers outside the aggregate.
/// </summary>
public sealed class Message
{
    private Message()
    {
    }

    private Message(
        MessageRole role,
        string content,
        DateTime createdAtUtc,
        int tokensIn,
        int tokensOut,
        string? toolCallsJson)
    {
        Role = role;
        Content = content;
        CreatedAt = createdAtUtc;
        TokensIn = tokensIn;
        TokensOut = tokensOut;
        ToolCallsJson = toolCallsJson;
    }

    public Guid Id { get; private set; }

    /// <summary>FK to the owning <see cref="Conversation.Id"/>.</summary>
    public Guid ConversationId { get; private set; }

    public MessageRole Role { get; private set; }

    /// <summary>Unbounded text. Stored as <c>TEXT</c> on SQLite, <c>nvarchar(max)</c> on SQL Server.</summary>
    public string Content { get; private set; } = string.Empty;

    public int TokensIn { get; private set; }

    public int TokensOut { get; private set; }

    /// <summary>Opaque serialized tool-call payload (provider-specific).</summary>
    public string? ToolCallsJson { get; private set; }

    /// <summary>UTC instant the message was recorded.</summary>
    public DateTime CreatedAt { get; private set; }

    internal static Message Create(
        MessageRole role,
        string content,
        DateTime createdAtUtc,
        int tokensIn,
        int tokensOut,
        string? toolCallsJson)
        => new(role, content, createdAtUtc, tokensIn, tokensOut, toolCallsJson);
}
