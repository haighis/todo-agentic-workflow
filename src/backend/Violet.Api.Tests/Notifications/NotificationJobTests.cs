using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Infrastructure.Notifications;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>
/// Plan-002 T24 — runs <see cref="NotificationJob.RunAsync"/> end-to-end with
/// the in-memory Hangfire storage and a <see cref="TestDispatcher"/> registered
/// in place of the real provider stack. Asserts the outbound message reached
/// the dispatcher and the <see cref="ScheduledJob"/> row transitioned to
/// <c>Succeeded</c>.
/// </summary>
public class NotificationJobTests : IClassFixture<NotificationJobTests.JobFactory>
{
    private readonly JobFactory _factory;

    public NotificationJobTests(JobFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RunAsync_Dispatches_And_Marks_Succeeded()
    {
        var user = await _factory.SeedUserAsync();

        // Arrange — preference + binding + scheduled-job row all owned by Alice.
        ScheduledJob job;
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(user.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var pref = NotificationPreference.Create(user.Id);
            pref.Upsert(Channel.Email, isEnabled: true, address: "alice@example.com",
                quietHoursStartLocal: null, quietHoursEndLocal: null, dailyCap: 0);
            db.NotificationPreferences.Add(pref);
            job = ScheduledJob.CreateNotification(
                ownerId: user.Id,
                jobType: ScheduledJobType.SendReminder,
                scheduledForUtc: _factory.Clock.UtcNow,
                channel: Channel.Email,
                templateId: "test_delivery",
                templateDataJson: "{}",
                relatedEntityId: null);
            db.ScheduledJobs.Add(job);
            await db.SaveChangesAsync();
            _factory.SignInAs(null);
        }

        // Act — invoke the job in a fresh scope.
        using (var scope = _factory.Services.CreateScope())
        {
            var notificationJob = scope.ServiceProvider.GetRequiredService<NotificationJob>();
            await notificationJob.RunAsync(job.Id);
        }

        // Assert — dispatcher saw exactly one send + row succeeded.
        _factory.EmailDispatcher.Sends.Should().HaveCount(1);
        var sent = _factory.EmailDispatcher.Sends.Single();
        sent.Address.Should().Be("alice@example.com");
        sent.UserId.Should().Be(user.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(user.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var reread = await db.ScheduledJobs.SingleAsync(j => j.Id == job.Id);
            reread.Status.Should().Be(ScheduledJobStatus.Succeeded);
        }
    }

    /// <summary>
    /// Bespoke factory that swaps in <see cref="TestDispatcher"/> instances
    /// for the email + no-op slots so the integration test never reaches a
    /// real provider.
    /// </summary>
    public sealed class JobFactory : VioletWebAppFactory
    {
        public TestDispatcher EmailDispatcher { get; } = TestDispatcher.WithChannel(Channel.Email);
        public TestDispatcher NoOpDispatcher { get; } = new TestDispatcher();

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                // Drop the real channel dispatchers and registry; install the test stand-ins.
                services.RemoveAll<IChannelDispatcher>();
                services.RemoveAll<INotificationChannelRegistry>();
                services.AddSingleton<IChannelDispatcher>(EmailDispatcher);
                services.AddSingleton<IChannelDispatcher>(NoOpDispatcher);
                services.AddSingleton<INotificationChannelRegistry>(sp =>
                    new NotificationChannelRegistry(sp.GetServices<IChannelDispatcher>()));
            });
        }
    }
}
