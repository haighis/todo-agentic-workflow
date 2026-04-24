using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Lists;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/lists</c>.
/// </summary>
public class ListEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public ListEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/lists");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_Then_Read_List_Returns_Paged_Envelope()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var createResponse = await client.PostAsJsonAsync("/api/v1/lists",
            new { name = "Kitchen", description = "Errands", colorHex = "#A1B2C3" });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        createResponse.Headers.Location.Should().NotBeNull();
        var created = await createResponse.ReadAsAsync<ListDto>();
        created.Name.Should().Be("Kitchen");

        using var listResponse = await client.GetAsync("/api/v1/lists");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await listResponse.ReadAsAsync<PagedResult<ListDto>>();
        envelope.Items.Should().ContainSingle().Which.Id.Should().Be(created.Id);
        envelope.TotalCount.Should().Be(1);
        envelope.NextCursor.Should().BeNull();
    }

    [Fact]
    public async Task Get_Missing_List_Returns_404_ProblemJson()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync($"/api/v1/lists/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Get_List_Owned_By_Other_User_Returns_404()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();
        using var aliceClient = _factory.CreateClient();
        await aliceClient.SignInAsync(alice.Id);

        using var createResponse = await aliceClient.PostAsJsonAsync("/api/v1/lists", new { name = "Alice private" });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var aliceList = await createResponse.ReadAsAsync<ListDto>();

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);

        using var response = await bobClient.GetAsync($"/api/v1/lists/{aliceList.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Create_List_With_Empty_Name_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsJsonAsync("/api/v1/lists", new { name = "" });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Delete_List_Returns_204_And_Subsequent_Get_404()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var create = await client.PostAsJsonAsync("/api/v1/lists", new { name = "Temp" });
        var list = await create.ReadAsAsync<ListDto>();

        using var delete = await client.DeleteAsync($"/api/v1/lists/{list.Id}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using var getAgain = await client.GetAsync($"/api/v1/lists/{list.Id}");
        getAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
