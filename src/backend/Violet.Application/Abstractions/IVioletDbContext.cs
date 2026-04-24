using Microsoft.EntityFrameworkCore;
using Violet.Domain.Conversations;
using Violet.Domain.Goals;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Domain.Todos;
using Violet.Domain.Users;

namespace Violet.Application.Abstractions;

/// <summary>
/// Thin abstraction over the EF Core <c>DbContext</c> so Application
/// handlers can query the persistence layer without referencing
/// <c>Violet.Infrastructure</c> directly. Phase 4–6 handlers require the
/// full aggregate catalogue (lists, todos, goals, conversations,
/// notification-preferences, scheduled-jobs, users).
/// </summary>
public interface IVioletDbContext
{
    DbSet<User> Users { get; }
    DbSet<Conversation> Conversations { get; }
    DbSet<TodoItem> TodoItems { get; }
    DbSet<TodoList> TodoLists { get; }
    DbSet<Goal> Goals { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }
    DbSet<ScheduledJob> ScheduledJobs { get; }
    DbSet<FailedDispatch> FailedDispatches { get; }
    DbSet<VerificationCode> VerificationCodes { get; }
    DbSet<NotificationAuditEntry> NotificationAuditEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
