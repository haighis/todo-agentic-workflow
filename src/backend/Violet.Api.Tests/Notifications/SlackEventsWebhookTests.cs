using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>Plan-002 T26 — Slack Events API webhook.</summary>
public class SlackEventsWebhookTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;
    private const string SigningSecret = "test-slack-signing-secret";

    public SlackEventsWebhookTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Url_Verification_Challenge_Is_Echoed()
    {
        using var client = _factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/v1/webhooks/slack/events",
            new { type = "url_verification", challenge = "cafecafecafe" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var stream = await response.Content.ReadAsStreamAsync();
        using var json = await JsonDocument.ParseAsync(stream);
        json.RootElement.GetProperty("challenge").GetString().Should().Be("cafecafecafe");
    }

    [Fact]
    public async Task Signed_Event_Callback_Is_Accepted()
    {
        var body = "{\"type\":\"event_callback\",\"event\":{\"type\":\"app_mention\"}}";
        var ts = "1700000000";
        var signature = Sign(ts, body);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/slack/events")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-Slack-Signature", signature);
        request.Headers.TryAddWithoutValidation("X-Slack-Request-Timestamp", ts);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unsigned_Event_Callback_Returns_400()
    {
        var body = "{\"type\":\"event_callback\",\"event\":{\"type\":\"app_mention\"}}";
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/slack/events")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static string Sign(string timestamp, string body)
    {
        var basestring = $"v0:{timestamp}:{body}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SigningSecret));
        return "v0=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(basestring)))
            .ToLowerInvariant();
    }
}
