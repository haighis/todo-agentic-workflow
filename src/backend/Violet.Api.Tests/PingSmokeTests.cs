using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Violet.Api.Tests;

/// <summary>
/// Sprint-0 smoke test asserting the minimal API boots and the /ping endpoint
/// returns the expected sentinel shape. Fulfills plan-003 T13.
/// </summary>
public class PingSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PingSmokeTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_Ping_Returns_200_With_Pong_True()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/ping");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<PingResponse>();
        payload.Should().NotBeNull();
        payload!.Pong.Should().BeTrue();
    }

    private sealed record PingResponse(bool Pong);
}
