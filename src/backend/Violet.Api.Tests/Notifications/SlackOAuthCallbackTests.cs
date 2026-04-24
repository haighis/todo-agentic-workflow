using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Enums;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>Plan-002 T29 — Slack OAuth callback hits WireMock'd token endpoint.</summary>
public class SlackOAuthCallbackTests : IClassFixture<SlackOAuthCallbackTests.OAuthFactory>
{
    private readonly OAuthFactory _factory;

    public SlackOAuthCallbackTests(OAuthFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Happy_Path_Stores_Binding_And_Redirects()
    {
        _factory.MockServer.ResetMappings();
        _factory.MockServer.ResetLogEntries();
        _factory.MockServer
            .Given(Request.Create().WithPath("/oauth.v2.access").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("""
                {
                  "ok": true,
                  "access_token": "xoxb-test-token",
                  "team": { "id": "T-team-1" },
                  "authed_user": { "id": "U-user-1" },
                  "incoming_webhook": { "channel_id": "C-channel-1" }
                }
                """));

        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
            });
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync(
            "/api/v1/notification-preferences/channels/slack/oauth/callback?code=auth-code-xyz");
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().Should().Be("/reach");

        _factory.SignInAs(user.Id);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = await db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .SingleAsync();
        var slack = pref.ChannelBindings.Single(b => b.Channel == Channel.Slack);
        slack.IsEnabled.Should().BeTrue();
        slack.Address.Should().Be("xoxb-test-token|C-channel-1");
        _factory.SignInAs(null);
    }

    [Fact]
    public async Task Missing_Code_Returns_400()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient(
            new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true,
            });
        await client.SignInAsync(user.Id);

        using var response = await client.GetAsync(
            "/api/v1/notification-preferences/channels/slack/oauth/callback");
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>
    /// Factory that synchronously starts a WireMock server in its constructor
    /// (before ConfigureWebHost runs) and stops it on disposal. Keeping the
    /// server local to the factory instance (rather than wiring a separate
    /// <c>IAsyncLifetime</c> fixture) sidesteps the WebApplicationFactory's
    /// own disposal ordering — the factory already owns the host lifecycle.
    /// </summary>
    public sealed class OAuthFactory : VioletWebAppFactory
    {
        public WireMock.Server.WireMockServer MockServer { get; }
        public string MockBaseUrl { get; }

        public OAuthFactory()
        {
            MockServer = WireMock.Server.WireMockServer.Start();
            MockBaseUrl = MockServer.Url!;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Notifications:Slack:ApiBaseUrl"] = MockBaseUrl,
                    ["Notifications:Slack:ClientId"] = "test-client-id",
                    ["Notifications:Slack:ClientSecret"] = "test-client-secret",
                    ["Notifications:Slack:RedirectUri"] = "http://localhost/slack/callback",
                });
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                MockServer.Stop();
                MockServer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
