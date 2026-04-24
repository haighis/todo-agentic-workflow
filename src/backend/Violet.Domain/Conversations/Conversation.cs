using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Conversations;

/// <summary>
/// A threaded agent chat session for a single user. Owns its ordered
/// <see cref="Message"/> collection.
/// </summary>
public sealed class Conversation : Entity, IOwnedByUser
{
    private readonly List<Message> _messages = new();

    private Conversation()
    {
    }

    private Conversation(Guid ownerId, DateTime startedAtUtc, ConversationType type)
    {
        OwnerId = ownerId;
        StartedAt = startedAtUtc;
        LastMessageAt = startedAtUtc;
        Type = type;
    }

    public Guid OwnerId { get; private set; }

    public DateTime StartedAt { get; private set; }

    public DateTime LastMessageAt { get; private set; }

    /// <summary>
    /// Kind of session. Defaults to <see cref="ConversationType.Chat"/>;
    /// the agent sidecar creates weekly-review threads with
    /// <see cref="ConversationType.WeeklyReview"/>. Plan-007 T29d.
    /// </summary>
    public ConversationType Type { get; private set; } = ConversationType.Chat;

    /// <summary>Ordered messages — oldest first. Only exposed read-only.</summary>
    public IReadOnlyList<Message> Messages => _messages.AsReadOnly();

    public static Conversation Start(
        Guid ownerId,
        DateTime startedAtUtc,
        ConversationType type = ConversationType.Chat)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Conversation(ownerId, startedAtUtc, type);
    }

    /// <summary>
    /// Appends a new message to the conversation and advances
    /// <see cref="LastMessageAt"/>.
    /// </summary>
    public Message AppendMessage(
        MessageRole role,
        string content,
        DateTime createdAtUtc,
        int tokensIn = 0,
        int tokensOut = 0,
        string? toolCallsJson = null)
    {
        if (string.IsNullOrEmpty(content))
        {
            throw new ArgumentException("Content is required.", nameof(content));
        }
        if (tokensIn < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tokensIn));
        }
        if (tokensOut < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tokensOut));
        }

        var message = Message.Create(role, content, createdAtUtc, tokensIn, tokensOut, toolCallsJson);
        _messages.Add(message);
        LastMessageAt = createdAtUtc;
        return message;
    }
}
