using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T32 smoke tests for <c>/api/v1/notification-preferences</c>.
/// </summary>
public class NotificationEndpointsTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public NotificationEndpointsTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Returns_401()
    {
        using var client = _factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/notification-preferences");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_Returns_Empty_Preference_On_First_Read()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync("/api/v1/notification-preferences");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.ReadAsAsync<NotificationPreferenceDto>();
        dto.Channels.Should().BeEmpty();
    }

    [Fact]
    public async Task Put_Replaces_Channels()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var payload = new
        {
            channels = new[]
            {
                new
                {
                    channel = (int)Channel.Email,
                    isEnabled = true,
                    address = "notify@example.com",
                    quietHoursStartLocal = (TimeOnly?)null,
                    quietHoursEndLocal = (TimeOnly?)null,
                    dailyCap = 5,
                },
            },
        };
        using var response = await client.PutAsJsonAsync("/api/v1/notification-preferences", payload);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = await response.ReadAsAsync<NotificationPreferenceDto>();
        dto.Channels.Should().ContainSingle().Which.Address.Should().Be("notify@example.com");
    }

    [Fact]
    public async Task Put_With_Empty_Address_Returns_422()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        var payload = new
        {
            channels = new[]
            {
                new { channel = (int)Channel.Email, isEnabled = true, address = "", dailyCap = 5 },
            },
        };
        using var response = await client.PutAsJsonAsync("/api/v1/notification-preferences", payload);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Send_Test_Returns_202()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsync(
            "/api/v1/notification-preferences/channels/Email/test", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Send_Test_Unknown_Channel_Returns_400()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        using var response = await client.PostAsync(
            "/api/v1/notification-preferences/channels/Carrier/test", content: null);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
