using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Me;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/me</c>.
/// </summary>
public class MeEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public MeEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Get_Me_Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/me");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_Me_Returns_200_With_Profile()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync("/api/v1/me");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var dto = await response.ReadAsAsync<UserProfileDto>();
        dto.Id.Should().Be(user.Id);
        dto.Email.Should().Be(user.Email);
    }

    [Fact]
    public async Task Patch_Me_Updates_Profile()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PatchAsJsonAsync("/api/v1/me",
            new { displayName = "Renamed", ianaTimeZone = "Europe/London" });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var dto = await response.ReadAsAsync<UserProfileDto>();
        dto.DisplayName.Should().Be("Renamed");
        dto.IanaTimeZone.Should().Be("Europe/London");
    }

    [Fact]
    public async Task Patch_Me_Without_Any_Field_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PatchAsJsonAsync("/api/v1/me",
            new { displayName = (string?)null, ianaTimeZone = (string?)null });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task Patch_Me_With_Unknown_TimeZone_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PatchAsJsonAsync("/api/v1/me",
            new { ianaTimeZone = "NotAZone/NotReal" });
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
