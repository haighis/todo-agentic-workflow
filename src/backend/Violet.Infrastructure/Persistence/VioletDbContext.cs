using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Conversations;
using Violet.Domain.Goals;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Domain.Todos;
using Violet.Domain.Users;

namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Root <see cref="DbContext"/> for the Violet application. Hosts one
/// <see cref="DbSet{TEntity}"/> per aggregate root and installs the global
/// query filter that pins every user-scoped read to the current user (ADR-005
/// + ADR-006). <see cref="User"/> itself is exempt from the filter — it is
/// the owner.
/// </summary>
public sealed class VioletDbContext : DbContext, IVioletDbContext
{
    private readonly ICurrentUserAccessor _currentUser;

    public VioletDbContext(DbContextOptions<VioletDbContext> options, ICurrentUserAccessor currentUser)
        : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<TodoList> TodoLists => Set<TodoList>();
    public DbSet<TodoItem> TodoItems => Set<TodoItem>();
    public DbSet<Goal> Goals => Set<Goal>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<ScheduledJob> ScheduledJobs => Set<ScheduledJob>();
    public DbSet<FailedDispatch> FailedDispatches => Set<FailedDispatch>();
    public DbSet<VerificationCode> VerificationCodes => Set<VerificationCode>();
    public DbSet<NotificationAuditEntry> NotificationAuditEntries => Set<NotificationAuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VioletDbContext).Assembly);

        // Global query filter — every user-scoped aggregate root reads the
        // current user id from the accessor. Returning null hides every row
        // (e.g. background-job contexts that haven't set a user).
        modelBuilder.Entity<TodoList>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<TodoItem>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<Goal>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<Conversation>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<NotificationPreference>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<ScheduledJob>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<FailedDispatch>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<VerificationCode>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
        modelBuilder.Entity<NotificationAuditEntry>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);
    }
}
