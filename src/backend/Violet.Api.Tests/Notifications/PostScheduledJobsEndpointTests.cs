using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.ScheduledJobs;
using Violet.Domain.Enums;
using Violet.Infrastructure.Persistence;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>
/// Plan-002 T24 — POST /api/v1/scheduled-jobs.
/// </summary>
public class PostScheduledJobsEndpointTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public PostScheduledJobsEndpointTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Returns_201_With_ScheduledJobDto_On_Happy_Path()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var body = new
        {
            scheduledFor = DateTimeOffset.UtcNow.AddHours(2),
            jobType = (int)ScheduledJobType.SendReminder,
            templateId = "reminder_task_due",
            channel = (int)Channel.Email,
            templateData = new Dictionary<string, string> { ["taskTitle"] = "ship docs" },
            relatedEntityId = (Guid?)null,
        };
        using var response = await client.PostAsJsonAsync("/api/v1/scheduled-jobs", body);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await response.Content.ReadFromJsonAsync<ScheduledJobDto>();
        dto.Should().NotBeNull();
        dto!.JobType.Should().Be(ScheduledJobType.SendReminder);
        dto.HangfireJobId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Returns_422_When_TemplateId_Missing()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var body = new
        {
            scheduledFor = DateTimeOffset.UtcNow.AddHours(2),
            jobType = (int)ScheduledJobType.SendReminder,
            templateId = "",
            channel = (int)Channel.Email,
            templateData = new Dictionary<string, string>(),
        };
        using var response = await client.PostAsJsonAsync("/api/v1/scheduled-jobs", body);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Other_Users_Cannot_See_Created_Row()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();

        using (var aliceClient = _factory.CreateClient())
        {
            await aliceClient.SignInAsync(alice.Id);
            var body = new
            {
                scheduledFor = DateTimeOffset.UtcNow.AddHours(1),
                jobType = (int)ScheduledJobType.SendReminder,
                templateId = "reminder_task_due",
                channel = (int)Channel.Email,
                templateData = new Dictionary<string, string>(),
            };
            using var resp = await aliceClient.PostAsJsonAsync("/api/v1/scheduled-jobs", body);
            resp.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);
        using var listResp = await bobClient.GetAsync("/api/v1/scheduled-jobs");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await listResp.Content.ReadFromJsonAsync<PagedResult<ScheduledJobDto>>();
        envelope!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Idempotency_Replays_Same_Response_For_Identical_Body()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var body = new
        {
            scheduledFor = DateTimeOffset.UtcNow.AddHours(3),
            jobType = (int)ScheduledJobType.SendReminder,
            templateId = "reminder_task_due",
            channel = (int)Channel.Email,
            templateData = new Dictionary<string, string> { ["taskTitle"] = "T" },
        };
        var key = Guid.NewGuid().ToString("N");

        async Task<ScheduledJobDto?> Send()
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/scheduled-jobs")
            {
                Content = JsonContent.Create(body),
            };
            req.Headers.Add("Idempotency-Key", key);
            using var resp = await client.SendAsync(req);
            resp.StatusCode.Should().Be(HttpStatusCode.Created);
            return await resp.Content.ReadFromJsonAsync<ScheduledJobDto>();
        }

        var first = await Send();
        var replay = await Send();
        first!.Id.Should().Be(replay!.Id);

        // Only one row was actually persisted.
        using var scope = _factory.Services.CreateScope();
        _factory.SignInAs(user.Id);
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var rows = db.ScheduledJobs.Where(j => j.OwnerId == user.Id).ToList();
        rows.Should().ContainSingle();
    }
}
