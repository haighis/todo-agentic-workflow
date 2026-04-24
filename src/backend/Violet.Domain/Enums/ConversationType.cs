namespace Violet.Domain.Enums;

/// <summary>
/// Kind of a <c>Conversation</c>. Plan-007 T29d adds this enum so the
/// sidecar can commit weekly-review sessions as a distinct type from
/// regular <c>Chat</c> threads.
/// </summary>
public enum ConversationType
{
    /// <summary>Ordinary interactive chat session (default).</summary>
    Chat = 0,

    /// <summary>Scheduled weekly-review session produced by the agent.</summary>
    WeeklyReview = 1,
}
