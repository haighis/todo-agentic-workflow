using System.Net;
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

/// <summary>Plan-002 T26 — Twilio STOP + status callbacks.</summary>
public class TwilioWebhookTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;
    // The Test env appsettings don't carry a Twilio auth token; pin it via
    // the test factory's ConfigureAppConfiguration — or accept the default
    // sentinel empty string and supply one through test env.
    private const string TwilioAuthToken = "test-twilio-auth-token";

    public TwilioWebhookTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Stop_Webhook_Disables_Binding_On_Valid_Signature()
    {
        var user = await _factory.SeedUserAsync();
        const string phone = "+15550009999";
        await SeedSmsBindingAsync(user.Id, phone, enabled: true);

        using var client = _factory.CreateClient();
        var url = new Uri(client.BaseAddress!, "/api/v1/webhooks/twilio/stop");
        var fields = new[]
        {
            new KeyValuePair<string, string>("From", phone),
            new KeyValuePair<string, string>("Body", "STOP"),
        };
        using var request = BuildSignedRequest(url, fields);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("<Response></Response>");

        // Assert binding disabled.
        _factory.SignInAs(user.Id);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = await db.NotificationPreferences
            .Include(p => p.ChannelBindings)
            .SingleAsync();
        pref.ChannelBindings.Single(b => b.Channel == Channel.Sms).IsEnabled.Should().BeFalse();
        _factory.SignInAs(null);
    }

    [Fact]
    public async Task Stop_Webhook_Returns_400_On_Invalid_Signature()
    {
        var user = await _factory.SeedUserAsync();
        await SeedSmsBindingAsync(user.Id, "+15550009999", enabled: true);

        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(
            HttpMethod.Post, "/api/v1/webhooks/twilio/stop")
        {
            Content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("From", "+15550009999"),
                new KeyValuePair<string, string>("Body", "STOP"),
            }),
        };
        request.Headers.TryAddWithoutValidation("X-Twilio-Signature", "bogus-signature");

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Status_Webhook_Updates_FailedDispatch_By_ProviderMessageId()
    {
        var user = await _factory.SeedUserAsync();
        const string sid = "SMabc123";
        await SeedFailedDispatchAsync(user.Id, providerMessageId: sid);

        using var client = _factory.CreateClient();
        var url = new Uri(client.BaseAddress!, "/api/v1/webhooks/twilio/sms-status");
        var fields = new[]
        {
            new KeyValuePair<string, string>("MessageSid", sid),
            new KeyValuePair<string, string>("MessageStatus", "delivered"),
        };
        using var request = BuildSignedRequest(url, fields);

        using var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        _factory.SignInAs(user.Id);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var row = await db.FailedDispatches.SingleAsync();
        row.ErrorCode.Should().Be("delivered");
        _factory.SignInAs(null);
    }

    private HttpRequestMessage BuildSignedRequest(Uri url, KeyValuePair<string, string>[] fields)
    {
        var sb = new StringBuilder(url.ToString());
        foreach (var pair in fields.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.Append(pair.Key).Append(pair.Value);
        }
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(TwilioAuthToken));
        var signature = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));

        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(fields),
        };
        request.Headers.TryAddWithoutValidation("X-Twilio-Signature", signature);
        return request;
    }

    private async Task SeedSmsBindingAsync(Guid userId, string phone, bool enabled)
    {
        _factory.SignInAs(userId);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var pref = NotificationPreference.Create(userId);
        pref.Upsert(Channel.Sms, isEnabled: enabled, address: phone,
            quietHoursStartLocal: null, quietHoursEndLocal: null, dailyCap: 10);
        db.NotificationPreferences.Add(pref);
        await db.SaveChangesAsync();
        _factory.SignInAs(null);
    }

    private async Task SeedFailedDispatchAsync(Guid userId, string providerMessageId)
    {
        _factory.SignInAs(userId);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
        var failed = FailedDispatch.Record(
            ownerId: userId,
            channel: Channel.Sms,
            templateId: "reminder_task_due",
            errorCode: "30001",
            errorMessage: "Queue overflow",
            attempts: 3,
            wasTransient: true,
            occurredUtc: _factory.Clock.UtcNow,
            providerMessageId: providerMessageId);
        db.FailedDispatches.Add(failed);
        await db.SaveChangesAsync();
        _factory.SignInAs(null);
    }
}
