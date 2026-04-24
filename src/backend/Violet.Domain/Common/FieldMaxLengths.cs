using Violet.Domain.Todos;

namespace Violet.Domain.Common;

/// <summary>
/// String length limits aligned with EF <c>HasMaxLength</c> for bounded columns;
/// for <c>TEXT</c> columns, these are the application-enforced caps.
/// </summary>
public static class FieldMaxLengths
{
    public const int TodoTitle = TodoItem.TitleMaxLength;
    public const int TodoDescription = 4000;
    public const int TodoListName = 200;
    public const int TodoListDescription = 2000;
    public const int GoalTitle = 200;
    public const int GoalDescription = 4000;
    public const int UserDisplayName = 200;
    public const int UserEmail = 320;
    public const int UserIanaTimeZone = 100;
    public const int ChannelBindingAddress = 320;
    public const int VerificationCodeAddress = 256;
    public const int ScheduledJobTemplateId = 128;
}
