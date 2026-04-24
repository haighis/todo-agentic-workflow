namespace Violet.Domain.Enums;

/// <summary>Lifecycle state of a <c>Goal</c> (ADR-005 aggregate table).</summary>
public enum GoalStatus
{
    Active = 0,
    Achieved = 1,
    Abandoned = 2,
}
