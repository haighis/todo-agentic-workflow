using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Goals;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/goals</c>.
/// </summary>
public class GoalEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public GoalEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/goals");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_Goal_Returns_201()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync("/api/v1/goals", new { title = "Run a marathon" });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        var dto = await response.ReadAsAsync<GoalDto>();
        dto.Title.Should().Be("Run a marathon");
        dto.DecomposedTodoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Get_Goals_Returns_Paged_Envelope()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var create = await client.PostAsJsonAsync("/api/v1/goals", new { title = "Goal A" });
        create.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await client.GetAsync("/api/v1/goals");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.ReadAsAsync<PagedResult<GoalDto>>();
        envelope.TotalCount.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Decompose_Records_Timestamp()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var create = await client.PostAsJsonAsync("/api/v1/goals", new { title = "Goal B" });
        var goal = await create.ReadAsAsync<GoalDto>();
        goal.LastDecomposedAt.Should().BeNull();

        using var response = await client.PostAsync($"/api/v1/goals/{goal.Id}/decompose", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.ReadAsAsync<GoalDto>();
        result.LastDecomposedAt.Should().NotBeNull();
        result.DecomposedTodoIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Missing_Goal_Returns_404()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync($"/api/v1/goals/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cross_User_Returns_404()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();
        using var aliceClient = _factory.CreateClient();
        await aliceClient.SignInAsync(alice.Id);
        using var create = await aliceClient.PostAsJsonAsync("/api/v1/goals", new { title = "Alice goal" });
        var aliceGoal = await create.ReadAsAsync<GoalDto>();

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);
        using var response = await bobClient.GetAsync($"/api/v1/goals/{aliceGoal.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_Goal_Empty_Title_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync("/api/v1/goals", new { title = "" });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
