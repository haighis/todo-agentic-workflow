using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;

namespace Violet.Domain.Goals;

/// <summary>
/// A user-level objective. The agent decomposes goals into todo items; the
/// back-reference is the <c>TodoItem.GoalId</c> FK.
/// </summary>
public sealed class Goal : Entity, IOwnedByUser
{
    private Goal()
    {
    }

    private Goal(Guid ownerId, string title, string? description, DateTime? targetDate)
    {
        OwnerId = ownerId;
        Title = title;
        Description = description;
        TargetDate = targetDate;
        Status = GoalStatus.Active;
    }

    public Guid OwnerId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTime? TargetDate { get; private set; }

    public GoalStatus Status { get; private set; }

    /// <summary>
    /// UTC instant the agent last decomposed this goal into tasks. Used to
    /// avoid re-decomposing on every chat turn.
    /// </summary>
    public DateTime? LastDecomposedAt { get; private set; }

    public static Goal Create(Guid ownerId, string title, string? description = null, DateTime? targetDate = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title is required.", nameof(title));
        }

        return new Goal(ownerId, title, description, targetDate);
    }

    public void Rename(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Title is required.", nameof(title));
        }
        Title = title;
    }

    public void UpdateDescription(string? description) => Description = description;

    public void SetTargetDate(DateTime? targetDate) => TargetDate = targetDate;

    /// <summary>Moves the goal to <see cref="GoalStatus.Achieved"/>. Throws if not active.</summary>
    public void MarkAchieved()
    {
        if (Status != GoalStatus.Active)
        {
            throw new InvalidOperationException(
                $"Only active goals may be marked achieved (current status: {Status}).");
        }
        Status = GoalStatus.Achieved;
    }

    /// <summary>Moves the goal to <see cref="GoalStatus.Abandoned"/>. Throws if not active.</summary>
    public void Abandon()
    {
        if (Status != GoalStatus.Active)
        {
            throw new InvalidOperationException(
                $"Only active goals may be abandoned (current status: {Status}).");
        }
        Status = GoalStatus.Abandoned;
    }

    /// <summary>Records that the agent decomposed this goal at <paramref name="utcNow"/>.</summary>
    public void RecordDecomposition(DateTime utcNow)
    {
        LastDecomposedAt = utcNow;
    }
}
