using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Domain.Scheduling;
using Violet.Domain.Users;
using Violet.Infrastructure.Notifications;
using Violet.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T24 — schedules a job and asserts both side-effects: the
/// <see cref="ScheduledJob"/> row exists and Hangfire's
/// <see cref="IBackgroundJobClient"/> received a Schedule call.
/// </summary>
public class HangfireNotificationSchedulerTests : IClassFixture<DbContextFixture>
{
    private readonly DbContextFixture _fixture;

    public HangfireNotificationSchedulerTests(DbContextFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ScheduleAsync_Persists_Row_And_Calls_BackgroundJobClient()
    {
        var user = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");

        // Arrange — seed the user (no current-user filter needed for User aggregate).
        _fixture.CurrentUser.UserId = null;
        await using (var seed = CreateOwnerStampingContext(user.Id))
        {
            seed.Users.Add(user);
            await seed.SaveChangesAsync();
        }

        var jobClient = new RecordingBackgroundJobClient();
        Guid id;
        await using (var db = CreateOwnerStampingContext(user.Id))
        {
            _fixture.CurrentUser.UserId = user.Id;
            var scheduler = new HangfireNotificationScheduler(db, jobClient);
            id = await scheduler.ScheduleAsync(
                userId: user.Id,
                channel: Channel.Email,
                templateId: "test_delivery",
                templateData: new Dictionary<string, string>(),
                at: new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero),
                jobType: ScheduledJobType.SendReminder);
        }

        // Assert — row exists, has Hangfire id attached.
        await using (var read = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = user.Id;
            var row = await read.ScheduledJobs.SingleAsync(j => j.Id == id);
            row.OwnerId.Should().Be(user.Id);
            row.JobType.Should().Be(ScheduledJobType.SendReminder);
            row.Channel.Should().Be(Channel.Email);
            row.TemplateId.Should().Be("test_delivery");
            row.HangfireJobId.Should().NotBeNullOrEmpty();
        }

        jobClient.Created.Should().HaveCount(1);
        jobClient.Created[0].State.Should().BeAssignableTo<ScheduledState>();
    }

    [Fact]
    public async Task CancelAsync_Marks_Row_And_Deletes_Hangfire_Job()
    {
        var user = User.Create("Bob", $"bob-{Guid.NewGuid():N}@example.com", "UTC");
        _fixture.CurrentUser.UserId = null;
        await using (var seed = CreateOwnerStampingContext(user.Id))
        {
            seed.Users.Add(user);
            await seed.SaveChangesAsync();
        }

        var jobClient = new RecordingBackgroundJobClient();
        Guid id;
        await using (var db = CreateOwnerStampingContext(user.Id))
        {
            _fixture.CurrentUser.UserId = user.Id;
            var scheduler = new HangfireNotificationScheduler(db, jobClient);
            id = await scheduler.ScheduleAsync(
                user.Id, Channel.Email, "test_delivery",
                new Dictionary<string, string>(),
                new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero));
            await scheduler.CancelAsync(id);
        }

        await using (var read = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = user.Id;
            var row = await read.ScheduledJobs.SingleAsync(j => j.Id == id);
            row.Status.Should().Be(ScheduledJobStatus.Cancelled);
        }
        jobClient.Deleted.Should().HaveCount(1);
    }

    private Persistence.VioletDbContext CreateOwnerStampingContext(Guid actingUser)
    {
        // Create a context with the OwnerStampingInterceptor wired so the
        // ScheduledJob row gets stamped with the user id we expect.
        var options = new DbContextOptionsBuilder<Persistence.VioletDbContext>()
            .UseSqlite(_fixture.ConnectionString)
            .AddInterceptors(
                new AuditFieldInterceptor(_fixture.GuidGenerator, _fixture.Clock),
                new OwnerStampingInterceptor(new TestCurrentUser(actingUser)))
            .Options;
        return new Persistence.VioletDbContext(options, _fixture.CurrentUser);
    }

    private sealed class TestCurrentUser : Application.Abstractions.ICurrentUser
    {
        public TestCurrentUser(Guid id) { Id = id; }
        public Guid Id { get; }
        public bool IsAuthenticated => true;
        public string IanaTimeZone => "UTC";
    }

    private sealed class RecordingBackgroundJobClient : IBackgroundJobClient
    {
        public List<(Job Job, IState State)> Created { get; } = new();
        public List<(string JobId, IState State)> StateChanges { get; } = new();

        // Delete(string jobId) is an extension on IBackgroundJobClient that
        // transitions the job to DeletedState via ChangeState — capturing
        // ChangeState here is enough to assert the cancellation path ran.
        public List<string> Deleted => StateChanges
            .Where(s => s.State is DeletedState)
            .Select(s => s.JobId)
            .ToList();

        public string Create(Job job, IState state)
        {
            Created.Add((job, state));
            return Guid.NewGuid().ToString("N");
        }

        public bool ChangeState(string jobId, IState state, string expectedState)
        {
            StateChanges.Add((jobId, state));
            return true;
        }
    }
}
