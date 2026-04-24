using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;
using Violet.Infrastructure.Notifications;
using Violet.Infrastructure.Persistence;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>Plan-002 T30 / T31 — signed-token unsubscribe POST + GET page.</summary>
public class UnsubscribeEndpointTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public UnsubscribeEndpointTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Post_With_Valid_Token_Disables_Binding()
    {
        var user = await _factory.SeedUserAsync();
        await SeedBindingAsync(user.Id, Channel.Email, enabled: true);

        var token = IssueToken(user.Id, Channel.Email);

        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Email/unsubscribe",
            new { token });
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        await AssertBindingDisabled(user.Id, Channel.Email);
    }

    [Fact]
    public async Task Post_With_Invalid_Token_Returns_400()
    {
        var user = await _factory.SeedUserAsync();
        await SeedBindingAsync(user.Id, Channel.Email, enabled: true);

        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/v1/notification-preferences/channels/Email/unsubscribe",
            new { token = "not-a-real-token" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Page_With_Valid_Token_Disables_Binding_And_Returns_Html()
    {
        var user = await _factory.SeedUserAsync();
        await SeedBindingAsync(user.Id, Channel.Sms, enabled: true);
        var token = IssueToken(user.Id, Channel.Sms);

        using var client = _factory.CreateClient();
        using var response = await client.GetAsync($"/unsubscribe?token={Uri.EscapeDataString(token)}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        var html = await response.Content.ReadAsStringAsync();
        html.Should().Contain("Unsubscribed");

        await AssertBindingDisabled(user.Id, Channel.Sms);
    }

    private string IssueToken(Guid userId, Channel channel)
    {
        using var scope = _factory.Services.CreateScope();
        var tokens = scope.ServiceProvider.GetRequiredService<UnsubscribeTokenFactory>();
        return tokens.Issue(userId, channel);
    }

    private async Task SeedBindingAsync(Guid userId, Channel channel, bool enabled)
    {
        _factory.SignInAs(userId);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = NotificationPreference.Create(userId);
        pref.Upsert(channel, isEnabled: enabled,
            address: channel == Channel.Email ? "alice@example.com" : "+15550001111",
            quietHoursStartLocal: null, quietHoursEndLocal: null, dailyCap: 10);
        db.NotificationPreferences.Add(pref);
        await db.SaveChangesAsync();
        _factory.SignInAs(null);
    }

    private async Task AssertBindingDisabled(Guid userId, Channel channel)
    {
        _factory.SignInAs(userId);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = await db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .SingleAsync();
        pref.ChannelBindings.Single(b => b.Channel == channel).IsEnabled.Should().BeFalse();
        _factory.SignInAs(null);
    }
}
