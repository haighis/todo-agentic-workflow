using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Lists;
using Violet.Application.Todos;
using Violet.Domain.Enums;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/todos</c>.
/// </summary>
public class TodoEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public TodoEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/todos");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_Todo_Returns_201_With_Location_And_DTO()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync("/api/v1/todos",
            new { title = "Write report", priority = (int)Priority.High });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Location.Should().NotBeNull();
        var dto = await response.ReadAsAsync<TodoItemDto>();
        dto.Title.Should().Be("Write report");
        dto.Priority.Should().Be(Priority.High);
    }

    [Fact]
    public async Task List_Todos_Emits_XTotalCount_Header_And_Paged_Envelope()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var create = await client.PostAsJsonAsync("/api/v1/todos", new { title = "Task 1" });
        create.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await client.GetAsync("/api/v1/todos");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.TryGetValues("X-Total-Count", out var totals).Should().BeTrue();
        totals!.Should().ContainSingle().Which.Should().Be("1");

        var envelope = await response.ReadAsAsync<PagedResult<TodoItemDto>>();
        envelope.Items.Should().ContainSingle();
        envelope.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task List_Todos_UnlistedOnly_Returns_Only_Todos_Without_List()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var listResp = await client.PostAsJsonAsync("/api/v1/lists", new { name = "Shopping" });
        listResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var list = await listResp.ReadAsAsync<ListDto>();

        using var unlisted = await client.PostAsJsonAsync("/api/v1/todos", new { title = "Inbox only" });
        unlisted.StatusCode.Should().Be(HttpStatusCode.Created);

        using var listed = await client.PostAsJsonAsync("/api/v1/todos",
            new { title = "On list", listId = list.Id });
        listed.StatusCode.Should().Be(HttpStatusCode.Created);

        using var response = await client.GetAsync("/api/v1/todos?unlistedOnly=true&status=All&pageSize=100");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.ReadAsAsync<PagedResult<TodoItemDto>>();
        envelope.Items.Should().ContainSingle();
        envelope.Items[0].Title.Should().Be("Inbox only");
        envelope.Items[0].ListId.Should().BeNull();
    }

    [Fact]
    public async Task List_Todos_With_Unknown_SortBy_Returns_400()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync("/api/v1/todos?sortBy=bogus");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Get_Todo_Owned_By_Other_User_Returns_404()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();

        using var aliceClient = _factory.CreateClient();
        await aliceClient.SignInAsync(alice.Id);
        using var create = await aliceClient.PostAsJsonAsync("/api/v1/todos", new { title = "Alice task" });
        var todo = await create.ReadAsAsync<TodoItemDto>();

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);
        using var response = await bobClient.GetAsync($"/api/v1/todos/{todo.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Complete_Twice_Second_Call_Returns_409()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var create = await client.PostAsJsonAsync("/api/v1/todos", new { title = "Do it" });
        var todo = await create.ReadAsAsync<TodoItemDto>();

        using var first = await client.PostAsync($"/api/v1/todos/{todo.Id}/complete", content: null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        using var second = await client.PostAsync($"/api/v1/todos/{todo.Id}/complete", content: null);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Defer_Pushes_Due_Date_Forward()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var originalDue = _factory.Clock.UtcNow.AddDays(1);
        using var create = await client.PostAsJsonAsync("/api/v1/todos",
            new { title = "Deferred task", dueDate = originalDue });
        var todo = await create.ReadAsAsync<TodoItemDto>();

        var later = originalDue.AddDays(3);
        using var defer = await client.PostAsJsonAsync(
            $"/api/v1/todos/{todo.Id}/defer",
            new { until = later });
        defer.StatusCode.Should().Be(HttpStatusCode.OK);
        var deferred = await defer.ReadAsAsync<TodoItemDto>();
        deferred.DeferralCount.Should().Be(1);
        deferred.DueDate.Should().BeCloseTo(later, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Create_Todo_Empty_Title_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync("/api/v1/todos", new { title = "" });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
