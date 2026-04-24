using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Today;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/today</c>.
/// </summary>
public class TodayEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public TodayEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/today");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Today_View_Buckets_Are_Empty_For_Fresh_User()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync("/api/v1/today");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await response.ReadAsAsync<TodayViewDto>();
        view.Overdue.Should().BeEmpty();
        view.DueToday.Should().BeEmpty();
        view.Suggestions.Should().BeEmpty();
    }

    [Fact]
    public async Task Overdue_And_DueToday_Populate_From_Todos()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var now = _factory.Clock.UtcNow;
        // Overdue — yesterday.
        using var overdue = await client.PostAsJsonAsync("/api/v1/todos", new
        {
            title = "Overdue", dueDate = now.AddDays(-1),
        });
        overdue.StatusCode.Should().Be(HttpStatusCode.Created);
        // DueToday — in ~6 hours (clock default is 09:00 UTC on 2026-01-01).
        using var due = await client.PostAsJsonAsync("/api/v1/todos", new
        {
            title = "DueToday", dueDate = now.AddHours(6),
        });
        due.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await client.GetAsync("/api/v1/today");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = await response.ReadAsAsync<TodayViewDto>();
        view.Overdue.Should().ContainSingle().Which.Title.Should().Be("Overdue");
        view.DueToday.Should().ContainSingle().Which.Title.Should().Be("DueToday");
    }
}
