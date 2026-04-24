using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Violet.Infrastructure.Notifications;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T24 — asserts that the three recurring jobs are registered with
/// the right cron expressions when <see cref="NotificationRecurringJobs.RegisterAll"/>
/// runs against a captured <see cref="IRecurringJobManager"/>.
/// </summary>
public class RecurringJobsConfigTests
{
    [Fact]
    public void RegisterAll_Adds_Three_Jobs_With_Expected_Cron_Schedules()
    {
        var manager = new RecordingRecurringJobManager();

        NotificationRecurringJobs.RegisterAll(manager);

        manager.Updates.Should().HaveCount(3);

        var daily = manager.Updates.Single(u => u.RecurringJobId == NotificationRecurringJobs.DailyNudgeJobId);
        daily.Cron.Should().Be(NotificationRecurringJobs.DailyNudgeCron);
        daily.Cron.Should().Be("0 8 * * *");

        var weekly = manager.Updates.Single(u => u.RecurringJobId == NotificationRecurringJobs.WeeklyReviewJobId);
        weekly.Cron.Should().Be(NotificationRecurringJobs.WeeklyReviewCron);
        weekly.Cron.Should().Be("0 17 * * 0");

        var prune = manager.Updates.Single(u => u.RecurringJobId == NotificationRecurringJobs.PruneConversationsJobId);
        prune.Cron.Should().Be(NotificationRecurringJobs.PruneConversationsCron);
        prune.Cron.Should().Be("0 3 * * *");
    }

    private sealed class RecordingRecurringJobManager : IRecurringJobManager
    {
        public List<RecurringEntry> Updates { get; } = new();

        public void AddOrUpdate(string recurringJobId, Job job, string cronExpression, RecurringJobOptions options)
        {
            Updates.Add(new RecurringEntry(recurringJobId, cronExpression));
        }
        public void AddOrUpdate(string recurringJobId, string queue, Job job, string cronExpression, RecurringJobOptions options)
        {
            Updates.Add(new RecurringEntry(recurringJobId, cronExpression));
        }
        public void RemoveIfExists(string recurringJobId) { }
        public void Trigger(string recurringJobId) { }
    }

    private sealed record RecurringEntry(string RecurringJobId, string Cron);
}
