using System.Net;
using System.Text;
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

/// <summary>Plan-002 T13 — Twilio dispatcher contract.</summary>
public class TwilioDispatcherTests : IClassFixture<WireMockServerFixture>
{
    private readonly WireMockServerFixture _wiremock;
    private const string Sid = "ACtest";

    public TwilioDispatcherTests(WireMockServerFixture wiremock)
    {
        _wiremock = wiremock;
    }

    private TwilioDispatcher BuildDispatcher()
    {
        _wiremock.Reset();
        var services = new ServiceCollection();
        services.AddHttpClient(TwilioDispatcher.HttpClientName);
        services.Configure<TwilioOptions>(o =>
        {
            o.AccountSid = Sid;
            o.AuthToken = "auth";
            o.FromNumber = "+15550000001";
            o.ApiBaseUrl = _wiremock.Url;
        });
        var sp = services.BuildServiceProvider();
        return new TwilioDispatcher(
            sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptionsMonitor<TwilioOptions>>(),
            NullLogger<TwilioDispatcher>.Instance);
    }

    private static OutboundMessage Msg() => new(
        UserId: Guid.NewGuid(),
        Address: "+15550009999",
        Subject: "S",
        Body: "Hello",
        TemplateId: "test_delivery",
        TemplateData: new Dictionary<string, string>(),
        IdempotencyKey: "k1");

    [Fact]
    public async Task Posts_To_Messages_Endpoint_With_Basic_Auth()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath($"/2010-04-01/Accounts/{Sid}/Messages.json").UsingPost())
            .RespondWith(Response.Create()
                .WithStatusCode(201)
                .WithBody("{\"sid\":\"SMabc\",\"status\":\"queued\"}"));

        var result = await dispatcher.SendAsync(Msg(), default);

        result.Success.Should().BeTrue();
        result.ProviderMessageId.Should().Be("SMabc");
        var log = _wiremock.Server.LogEntries.Single();
        log.RequestMessage.Headers!.Should().ContainKey("Authorization");
        var auth = log.RequestMessage.Headers!["Authorization"].Single();
        auth.Should().StartWith("Basic ");
        var decoded = Encoding.ASCII.GetString(Convert.FromBase64String(auth["Basic ".Length..]));
        decoded.Should().Be($"{Sid}:auth");
        log.RequestMessage.Headers!.Should().ContainKey("Idempotency-Key");
    }

    [Fact]
    public async Task Maps_429_To_Transient()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath($"/2010-04-01/Accounts/{Sid}/Messages.json").UsingPost())
            .RespondWith(Response.Create().WithStatusCode((int)HttpStatusCode.TooManyRequests));

        var result = await dispatcher.SendAsync(Msg(), default);
        result.IsTransient.Should().BeTrue();
    }

    [Fact]
    public async Task Maps_400_To_Permanent()
    {
        var dispatcher = BuildDispatcher();
        _wiremock.Server
            .Given(Request.Create().WithPath($"/2010-04-01/Accounts/{Sid}/Messages.json").UsingPost())
            .RespondWith(Response.Create().WithStatusCode((int)HttpStatusCode.BadRequest));

        var result = await dispatcher.SendAsync(Msg(), default);
        result.Success.Should().BeFalse();
        result.IsTransient.Should().BeFalse();
    }

    [Fact]
    public void Channel_Property_Is_Sms()
    {
        BuildDispatcher().Channel.Should().Be(Channel.Sms);
    }
}
