using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Conversations;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/conversations</c> (non-SSE).
/// </summary>
public class ConversationEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public ConversationEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/conversations");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_And_Get_Roundtrip()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var createResponse = await client.PostAsJsonAsync(
            "/api/v1/conversations",
            new { type = 0 });
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        createResponse.Headers.Location.Should().NotBeNull();
        var created = await createResponse.ReadAsAsync<ConversationDto>();

        using var list = await client.GetAsync("/api/v1/conversations");
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await list.ReadAsAsync<PagedResult<ConversationSummaryDto>>();
        envelope.TotalCount.Should().Be(1);

        using var detail = await client.GetAsync($"/api/v1/conversations/{created.Id}");
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Cross_User_Get_Returns_404()
    {
        var (alice, bob) = await _factory.SeedTwoUsersAsync();

        using var aliceClient = _factory.CreateClient();
        await aliceClient.SignInAsync(alice.Id);
        using var create = await aliceClient.PostAsJsonAsync("/api/v1/conversations", new { type = 0 });
        var convo = await create.ReadAsAsync<ConversationDto>();

        using var bobClient = _factory.CreateClient();
        await bobClient.SignInAsync(bob.Id);
        using var response = await bobClient.GetAsync($"/api/v1/conversations/{convo.Id}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Missing_Conversation_Returns_404()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync($"/api/v1/conversations/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
