using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Todos;

/// <summary>
/// A single task owned by a user. Optionally linked to a <c>TodoList</c>
/// (null = inbox) and/or a <c>Goal</c> (set when produced by goal decomposition).
/// </summary>
public sealed class TodoItem : Entity, IOwnedByUser
{
    /// <summary>Maximum length of <see cref="Title"/> per ADR-005.</summary>
    public const int TitleMaxLength = 200;

    private TodoItem()
    {
    }

    private TodoItem(
        Guid ownerId,
        string title,
        string? description,
        Guid? listId,
        Guid? goalId,
        Priority priority,
        DateTime? dueDate,
        int sortOrder)
    {
        OwnerId = ownerId;
        Title = title;
        Description = description;
        ListId = listId;
        GoalId = goalId;
        Priority = priority;
        DueDate = dueDate;
        SortOrder = sortOrder;
    }

    public Guid OwnerId { get; private set; }

    /// <summary>FK to a <c>TodoList</c>. Null means the item sits in the inbox.</summary>
    public Guid? ListId { get; private set; }

    /// <summary>FK to a <c>Goal</c>. Set when produced by goal decomposition.</summary>
    public Guid? GoalId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public bool IsCompleted { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public Priority Priority { get; private set; } = Priority.None;

    /// <summary>Due date in UTC. The user's timezone resolves "today" semantics.</summary>
    public DateTime? DueDate { get; private set; }

    /// <summary>Manual reorder index within the containing list.</summary>
    public int SortOrder { get; private set; }

    /// <summary>Incremented each time the due date is pushed forward.</summary>
    public int DeferralCount { get; private set; }

    /// <summary>
    /// Free-form reason the agent scored a nudge against this item in the
    /// most recent <c>/internal/score-nudges</c> call. Null when no nudge
    /// has been attached. Plan-007 T29d.
    /// </summary>
    public string? LastNudgeReason { get; private set; }

    public static TodoItem Create(
        Guid ownerId,
        string title,
        string? description = null,
        Guid? listId = null,
        Guid? goalId = null,
        Priority priority = Priority.None,
        DateTime? dueDate = null,
        int sortOrder = 0)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title is required.", nameof(title));
        }
        if (title.Length > TitleMaxLength)
        {
            throw new ArgumentException(
                $"Title must be at most {TitleMaxLength} characters.", nameof(title));
        }

        return new TodoItem(ownerId, title, description, listId, goalId, priority, dueDate, sortOrder);
    }

    public void Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title is required.", nameof(title));
        }
        if (title.Length > TitleMaxLength)
        {
            throw new ArgumentException(
                $"Title must be at most {TitleMaxLength} characters.", nameof(title));
        }
        Title = title;
    }

    public void UpdateDescription(string? description) => Description = description;

    public void SetPriority(Priority priority) => Priority = priority;

    /// <summary>
    /// Sets (or clears) the due date. Unlike <see cref="Defer"/>, this does
    /// not increment <see cref="DeferralCount"/> — it's the API-level partial
    /// update path for Plan-007 T23. Throws when the item is already completed.
    /// </summary>
    public void SetDueDate(DateTime? dueDateUtc)
    {
        if (IsCompleted)
        {
            throw new InvalidOperationException("Cannot change the due date on a completed todo.");
        }
        DueDate = dueDateUtc is null
            ? null
            : DateTime.SpecifyKind(dueDateUtc.Value, DateTimeKind.Utc);
    }

    public void SetList(Guid? listId) => ListId = listId;

    public void SetGoal(Guid? goalId) => GoalId = goalId;

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;

    /// <summary>Marks the item complete. Throws if already completed.</summary>
    public void Complete(DateTime? completedAtUtc = null)
    {
        if (IsCompleted)
        {
            throw new InvalidOperationException("Todo item is already completed.");
        }
        IsCompleted = true;
        CompletedAt = completedAtUtc ?? DateTime.UtcNow;
    }

    /// <summary>Reopens a completed item. Throws if not completed.</summary>
    public void Reopen()
    {
        if (!IsCompleted)
        {
            throw new InvalidOperationException("Todo item is not completed.");
        }
        IsCompleted = false;
        CompletedAt = null;
    }

    /// <summary>
    /// Attaches (or clears) the agent's nudge reason. Trivial setter — the
    /// agent owns the scoring logic; the aggregate just records the string.
    /// Plan-007 T29d.
    /// </summary>
    public void SetNudgeReason(string? reason) =>
        LastNudgeReason = string.IsNullOrWhiteSpace(reason) ? null : reason;

    /// <summary>
    /// Pushes the due date to <paramref name="newDue"/> and increments
    /// <see cref="DeferralCount"/>. Throws if the new due date is not strictly
    /// later than the current one, or if the item is already completed.
    /// </summary>
    public void Defer(DateTime newDue)
    {
        if (IsCompleted)
        {
            throw new InvalidOperationException("Cannot defer a completed todo item.");
        }
        if (DueDate is { } current && newDue <= current)
        {
            throw new ArgumentException(
                "Deferred due date must be strictly later than the current due date.",
                nameof(newDue));
        }
        DueDate = newDue;
        DeferralCount++;
    }
}
