using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Violet.Infrastructure.Notifications;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>Plan-002 T16/T17 — webhook signature verification helpers.</summary>
public class WebhookSignatureTests
{
    [Fact]
    public void Slack_VerifyWebhookSignature_Accepts_Correctly_Signed_Request()
    {
        const string secret = "shhh-secret";
        const string ts = "1700000000";
        const string body = "payload=ok";
        var basestring = $"v0:{ts}:{body}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = "v0=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(basestring))).ToLowerInvariant();

        SlackDispatcher.VerifyWebhookSignature(secret, ts, body, sig).Should().BeTrue();
    }

    [Fact]
    public void Slack_VerifyWebhookSignature_Rejects_Tampered_Body()
    {
        const string secret = "shhh-secret";
        const string ts = "1700000000";
        const string body = "payload=ok";
        var basestring = $"v0:{ts}:{body}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var sig = "v0=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(basestring))).ToLowerInvariant();

        SlackDispatcher.VerifyWebhookSignature(secret, ts, body + "tampered", sig).Should().BeFalse();
    }

    [Fact]
    public void Twilio_VerifyWebhookSignature_Round_Trip()
    {
        const string token = "twilio-auth-token";
        const string url = "https://example.com/api/v1/webhooks/twilio/stop";
        var fields = new[]
        {
            new KeyValuePair<string, string>("From", "+15551234567"),
            new KeyValuePair<string, string>("Body", "STOP"),
        };

        var sb = new StringBuilder(url);
        foreach (var f in fields.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.Append(f.Key).Append(f.Value);
        }
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(token));
        var sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));

        TwilioDispatcher.VerifyWebhookSignature(token, url, fields, sig).Should().BeTrue();
        TwilioDispatcher.VerifyWebhookSignature(token, url, fields, "wrong-sig").Should().BeFalse();
    }
}
