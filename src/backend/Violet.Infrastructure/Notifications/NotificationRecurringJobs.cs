using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Abstractions;
using Violet.Infrastructure.Persistence;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Hangfire recurring job entry points + the <see cref="RegisterAll"/>
/// helper that wires them onto a <see cref="IRecurringJobManager"/>.
/// Plan-002 T22.
/// </summary>
/// <remarks>
/// Each method is invoked by Hangfire's recurring scheduler with no
/// arguments; the methods enumerate every user via <c>SystemScope</c> and fan
/// out the work to the agent sidecar (or, for prune, run a system-wide
/// EF query). The method names are stable — Hangfire's recurring-job catalogue
/// keys on them, so renaming them retroactively orphans the prior schedule.
/// </remarks>
public sealed class NotificationRecurringJobs
{
    /// <summary>Cron: 08:00 UTC daily.</summary>
    public const string DailyNudgeCron = "0 8 * * *";
    /// <summary>Cron: 17:00 UTC every Sunday.</summary>
    public const string WeeklyReviewCron = "0 17 * * 0";
    /// <summary>Cron: 03:00 UTC daily.</summary>
    public const string PruneConversationsCron = "0 3 * * *";

    public const string DailyNudgeJobId = "violet:daily-nudge-scorer";
    public const string WeeklyReviewJobId = "violet:weekly-review-composer";
    public const string PruneConversationsJobId = "violet:prune-conversations";

    private readonly IServiceProvider _rootProvider;
    private readonly IAgentSidecarClient _sidecar;
    private readonly ILogger<NotificationRecurringJobs> _logger;

    public NotificationRecurringJobs(
        IServiceProvider rootProvider,
        IAgentSidecarClient sidecar,
        ILogger<NotificationRecurringJobs> logger)
    {
        _rootProvider = rootProvider ?? throw new ArgumentNullException(nameof(rootProvider));
        _sidecar = sidecar ?? throw new ArgumentNullException(nameof(sidecar));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>Registers all three recurring jobs against <paramref name="manager"/>.</summary>
    public static void RegisterAll(IRecurringJobManager manager)
    {
        if (manager is null) { throw new ArgumentNullException(nameof(manager)); }

        manager.AddOrUpdate<NotificationRecurringJobs>(
            DailyNudgeJobId,
            job => job.RunDailyNudgeScorerAsync(),
            DailyNudgeCron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        manager.AddOrUpdate<NotificationRecurringJobs>(
            WeeklyReviewJobId,
            job => job.RunWeeklyReviewComposerAsync(),
            WeeklyReviewCron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        manager.AddOrUpdate<NotificationRecurringJobs>(
            PruneConversationsJobId,
            job => job.RunPruneConversationsAsync(),
            PruneConversationsCron,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
    }

    /// <summary>
    /// Iterates users and invokes the agent sidecar's score-nudges endpoint
    /// for each. TODO(plan-002 Phase 4): per-user-tz dispatch instead of
    /// a single 08:00 UTC fan-out.
    /// </summary>
    public async Task RunDailyNudgeScorerAsync()
    {
        foreach (var userId in await EnumerateUserIdsAsync().ConfigureAwait(false))
        {
            try
            {
                await _sidecar.PostAsync("/internal/score-nudges", userId, payload: null, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Daily nudge scorer failed for user {UserId}.", userId);
            }
        }
    }

    /// <summary>
    /// Sunday weekly-review composer fan-out. Calls into the agent sidecar
    /// per user.
    /// </summary>
    public async Task RunWeeklyReviewComposerAsync()
    {
        foreach (var userId in await EnumerateUserIdsAsync().ConfigureAwait(false))
        {
            try
            {
                await _sidecar.PostAsync("/internal/weekly-review", userId, payload: null, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Weekly review composer failed for user {UserId}.", userId);
            }
        }
    }

    /// <summary>
    /// System-wide message-row prune: drops any <c>Message</c> older than 90 days.
    /// </summary>
    public async Task RunPruneConversationsAsync()
    {
        await PruneConversationsAsync().ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<Guid>> EnumerateUserIdsAsync()
    {
        using var scope = _rootProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IVioletDbContext>();
        // The User aggregate is exempt from the global query filter — but we
        // still call IgnoreQueryFilters here because the query lives outside
        // any user impersonation scope and we want to be explicit that the
        // bypass is deliberate.
        return await db.Users.IgnoreQueryFilters().Select(u => u.Id).ToListAsync().ConfigureAwait(false);
    }

    internal async Task PruneConversationsAsync()
    {
        using var scope = _rootProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var cutoff = clock.UtcNow.AddDays(-90);

        // Bulk delete in batches of 500. Uses ExecuteDeleteAsync so the work
        // happens server-side without round-tripping each row.
        const int batchSize = 500;
        while (true)
        {
            var ids = await db.Set<Domain.Conversations.Message>()
                .IgnoreQueryFilters()
                .Where(m => m.CreatedAt < cutoff)
                .OrderBy(m => m.CreatedAt)
                .Select(m => m.Id)
                .Take(batchSize)
                .ToListAsync()
                .ConfigureAwait(false);
            if (ids.Count == 0)
            {
                break;
            }
            await db.Set<Domain.Conversations.Message>()
                .IgnoreQueryFilters()
                .Where(m => ids.Contains(m.Id))
                .ExecuteDeleteAsync()
                .ConfigureAwait(false);
            if (ids.Count < batchSize)
            {
                break;
            }
        }
    }
}
