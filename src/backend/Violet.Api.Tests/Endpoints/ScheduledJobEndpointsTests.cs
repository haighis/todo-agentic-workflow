using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.ScheduledJobs;
using Violet.Domain.Scheduling;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/scheduled-jobs</c>.
/// </summary>
public class ScheduledJobEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public ScheduledJobEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/scheduled-jobs");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task List_Empty_Returns_Paged_Envelope()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync("/api/v1/scheduled-jobs");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.ReadAsAsync<PagedResult<ScheduledJobDto>>();
        envelope.Items.Should().BeEmpty();
        envelope.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Cancel_Returns_204()
    {
        var user = await _factory.SeedUserAsync();
        ScheduledJob job;
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(user.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            job = ScheduledJob.Create(user.Id, Violet.Domain.Enums.ScheduledJobType.SendReminder,
                _factory.Clock.UtcNow.AddHours(1));
            db.ScheduledJobs.Add(job);
            await db.SaveChangesAsync();
            _factory.SignInAs(null);
        }

        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);
        using var response = await client.DeleteAsync($"/api/v1/scheduled-jobs/{job.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Cancel_Missing_Returns_404()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.DeleteAsync($"/api/v1/scheduled-jobs/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cross_User_Cancel_Returns_404()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();
        ScheduledJob aliceJob;
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(alice.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            aliceJob = ScheduledJob.Create(alice.Id, Violet.Domain.Enums.ScheduledJobType.SendReminder,
                _factory.Clock.UtcNow.AddHours(1));
            db.ScheduledJobs.Add(aliceJob);
            await db.SaveChangesAsync();
            _factory.SignInAs(null);
        }

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);
        using var response = await bobClient.DeleteAsync($"/api/v1/scheduled-jobs/{aliceJob.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
