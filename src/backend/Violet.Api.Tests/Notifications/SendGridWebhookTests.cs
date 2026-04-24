using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;
using Violet.Infrastructure.Persistence;
using Xunit;

namespace Violet.Api.Tests.Notifications;

/// <summary>Plan-002 T26 — SendGrid event webhook.</summary>
public class SendGridWebhookTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;
    private const string SigningKey = "test-sendgrid-webhook-key";

    public SendGridWebhookTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Valid_Signed_Event_Updates_FailedDispatch()
    {
        var user = await _factory.SeedUserAsync();
        const string messageId = "msg-1234567890";
        await SeedFailedDispatchAsync(user.Id, messageId);

        var body = "[{\"email\":\"alice@example.com\",\"timestamp\":1700000000,"
            + $"\"event\":\"bounce\",\"reason\":\"550 rejected\",\"sg_message_id\":\"{messageId}\"}}]";
        var ts = "1700000001";
        var signature = Sign(ts, body);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sendgrid/events")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(
            "X-Twilio-Email-Event-Webhook-Signature", signature);
        request.Headers.TryAddWithoutValidation(
            "X-Twilio-Email-Event-Webhook-Timestamp", ts);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.SignInAs(user.Id);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var row = await db.FailedDispatches.SingleAsync();
        row.ErrorCode.Should().Be("bounce");
        row.ErrorMessage.Should().Be("550 rejected");
        _factory.SignInAs(null);
    }

    [Fact]
    public async Task Invalid_Signature_Returns_400()
    {
        var user = await _factory.SeedUserAsync();
        await SeedFailedDispatchAsync(user.Id, "anything");
        const string body = "[{\"email\":\"a@b\",\"event\":\"bounce\"}]";

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/sendgrid/events")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation(
            "X-Twilio-Email-Event-Webhook-Signature", "totally-bogus");
        request.Headers.TryAddWithoutValidation(
            "X-Twilio-Email-Event-Webhook-Timestamp", "1700000001");

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static string Sign(string timestamp, string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SigningKey));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp + body));
        return Convert.ToBase64String(hash);
    }

    private async Task SeedFailedDispatchAsync(Guid userId, string providerMessageId)
    {
        _factory.SignInAs(userId);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var failed = FailedDispatch.Record(
            ownerId: userId,
            channel: Channel.Email,
            templateId: "reminder_task_due",
            errorCode: "503",
            errorMessage: "transient",
            attempts: 3,
            wasTransient: true,
            occurredUtc: _factory.Clock.UtcNow,
            providerMessageId: providerMessageId);
        db.FailedDispatches.Add(failed);
        await db.SaveChangesAsync();
        _factory.SignInAs(null);
    }
}
