using System.Net;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Infrastructure.Notifications;
using Violet.Testing;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T13 — verifies the Slack dispatcher posts to <c>chat.postMessage</c>
/// with the right headers, classifies common error codes, and surfaces
/// 429/5xx as transient + permanent errors as permanent.
/// </summary>
public class SlackDispatcherTests : IClassFixture<WireMockServerFixture>
{
    private readonly WireMockServerFixture _wiremock;

    public SlackDispatcherTests(WireMockServerFixture wiremock)
    {
        _wiremock = wiremock;
    }

    private SlackDispatcher BuildDispatcher()
    {
        _wiremock.Reset();
        var services = new ServiceCollection();
        services.AddHttpClient(SlackDispatcher.HttpClientName);
        services.Configure<SlackOptions>(o =>
        {
            o.ClientId = "id"; o.ClientSecret = "secret"; o.SigningSecret = "sign";
            o.RedirectUri = "http://test"; o.ApiBaseUrl = _wiremock.Url;
        });
        var sp = services.BuildServiceProvider();
        return new SlackDispatcher(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptionsMonitor<SlackOptions>>(),
            NullLogger<SlackDispatcher>.Instance);
    }

    private static OutboundMessage Msg(string address) => new(
        UserId: Guid.NewGuid(),
        Address: address,
        Subject: "S",
        Body: "Hello from Violet",
        TemplateId: "test_delivery",
        TemplateData: new Dictionary<string, string>(),
        IdempotencyKey: "abc123");

    [Fact]
    public async Task Posts_To_chat_postMessage_With_Bearer_And_Idempotency_Header()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath("/chat.postMessage").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithHeader("Content-Type", "application/json")
                .WithBody("{\"ok\":true,\"ts\":\"1700000000.000100\"}"));

        var result = await dispatcher.SendAsync(Msg("xoxb-123|C12345"), default);

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("1700000000.000100");

        var log = _wiremock.Server.LogEntries.Single();
        log.RequestMessage.Headers!.Should().ContainKey("Authorization");
        log.RequestMessage.Headers!["Authorization"].Single().Should().Be("Bearer xoxb-123");
        log.RequestMessage.Headers!.Should().ContainKey("X-Idempotency-Key");
        log.RequestMessage.BodyAsJson.Should().NotBeNull();
    }

    [Fact]
    public async Task Maps_Token_Revoked_To_Permanent_Failure()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath("/chat.postMessage").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("{\"ok\":false,\"error\":\"token_revoked\"}"));

        var result = await dispatcher.SendAsync(Msg("xoxb-123|C12345"), default);
        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeFalse();
        result.ErrorCode.Should().Be("token_revoked");
    }

    [Fact]
    public async Task Maps_429_To_Transient()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath("/chat.postMessage").UsingPost())
            .RespondWith(Response.Create().WithStatusCode((int)HttpStatusCode.TooManyRequests));

        var result = await dispatcher.SendAsync(Msg("xoxb-123|C12345"), default);
        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeTrue();
    }

    [Fact]
    public async Task Maps_403_To_Permanent()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath("/chat.postMessage").UsingPost())
            .RespondWith(Response.Create().WithStatusCode((int)HttpStatusCode.Forbidden));

        var result = await dispatcher.SendAsync(Msg("xoxb-123|C12345"), default);
        result.IsTransient.Should().BeFalse();
        result.ErrorCode.Should().Be("403");
    }

    [Fact]
    public void Channel_Property_Is_Slack()
    {
        var dispatcher = BuildDispatcher();
        dispatcher.Channel.Should().Be(Channel.Slack);
    }
}
