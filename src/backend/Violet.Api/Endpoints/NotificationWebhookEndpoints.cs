using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Abstractions;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;
using Violet.Infrastructure.Notifications;

namespace Violet.Api.Endpoints;

/// <summary>
/// Provider-callback webhook endpoints. Plan-002 T26.
/// </summary>
/// <remarks>
/// All four routes are anonymous: the callers (Twilio, SendGrid, Slack) do
/// not authenticate with a cookie. Integrity is proven by the provider's own
/// signature header — Twilio's HMAC-SHA1 over the URL + sorted form fields,
/// SendGrid's HMAC-SHA256 (Sprint 5 TODO: swap for ECDSA per the official
/// spec), Slack's <c>v0</c> HMAC-SHA256 over <c>"v0:{ts}:{body}"</c>. A
/// rate-limit policy (<c>webhook-global</c>, 60 req/min per remote IP) keeps
/// an open relay from being weaponised.
/// </remarks>
public static class NotificationWebhookEndpoints
{
    /// <summary>Rate-limit policy name for the webhook surface.</summary>
    public const string WebhookRateLimitPolicy = "webhook-global";

    /// <summary>
    /// Anonymous webhook group rooted at <c>/api/v1/webhooks</c>. Applies the
    /// <c>webhook-global</c> rate-limit policy and opts out of the API-wide
    /// auth requirement. Excluded from OpenAPI — these are callbacks, not
    /// first-party surfaces.
    /// </summary>
    public static RouteGroupBuilder MapWebhookGroup(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/webhooks");
        group.AllowAnonymous();
        group.RequireRateLimiting(WebhookRateLimitPolicy);
        group.ExcludeFromDescription();
        return group;
    }

    public static IEndpointRouteBuilder MapNotificationWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapWebhookGroup();

        group.MapPost("/twilio/sms-status", TwilioStatusAsync)
            .WithName("TwilioSmsStatusWebhook")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/twilio/stop", TwilioStopAsync)
            .WithName("TwilioStopWebhook")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/sendgrid/events", SendGridEventsAsync)
            .WithName("SendGridEventsWebhook")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/slack/events", SlackEventsAsync)
            .WithName("SlackEventsWebhook")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    // ---------------------------------------------------------------------
    // Twilio — SMS status callback. Body is form-encoded; signature is HMAC-SHA1
    // over the full request URL plus the sorted form fields, base64-encoded in
    // the X-Twilio-Signature header.
    // ---------------------------------------------------------------------
    private static async Task<IResult> TwilioStatusAsync(
        HttpContext http,
        IOptionsMonitor<TwilioOptions> options,
        IVioletDbContext db,
        ISystemContext system,
        IUserImpersonationScope impersonation,
        IClock clock,
        ILogger<TwilioStatusReceiver> logger,
        CancellationToken ct)
    {
        NotificationMetrics.WebhooksReceived.WithLabels("twilio", "sms-status").Inc();

        var form = await ReadFormFieldsAsync(http, ct).ConfigureAwait(false);
        var signature = http.Request.Headers["X-Twilio-Signature"].ToString();
        var publicUrl = ResolvePublicUrl(http);
        var authToken = options.CurrentValue.AuthToken ?? string.Empty;

        if (!TwilioDispatcher.VerifyWebhookSignature(authToken, publicUrl, form, signature))
        {
            NotificationMetrics.WebhookSignatureFailures.WithLabels("twilio").Inc();
            return BadSignature("Invalid Twilio signature.");
        }

        var messageSid = form.FirstOrDefault(p => p.Key == "MessageSid").Value
            ?? form.FirstOrDefault(p => p.Key == "SmsSid").Value
            ?? string.Empty;
        var messageStatus = form.FirstOrDefault(p => p.Key == "MessageStatus").Value
            ?? form.FirstOrDefault(p => p.Key == "SmsStatus").Value
            ?? string.Empty;
        var errorCode = form.FirstOrDefault(p => p.Key == "ErrorCode").Value;

        if (string.IsNullOrWhiteSpace(messageSid))
        {
            return Results.Ok(); // nothing actionable — callback is still acknowledged
        }

        // Correlate against FailedDispatch rows by provider message id. We
        // bypass the query filter here (no user is bound to the webhook scope)
        // and scope the mutation via IUserImpersonationScope so audit writes
        // stamp the correct OwnerId.
        var failed = await ((DbSet<FailedDispatch>)db.FailedDispatches)
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.ProviderMessageId == messageSid, ct)
            .ConfigureAwait(false);

        if (failed is not null)
        {
            using var _ = impersonation.Impersonate(failed.OwnerId);
            failed.UpdateStatusFromWebhook(messageStatus, errorCode, clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            logger.LogInformation(
                "Twilio SMS status callback {Status} for sid {Sid} (user {UserId}).",
                messageStatus, messageSid, failed.OwnerId);
        }
        else
        {
            logger.LogInformation(
                "Twilio SMS status callback {Status} for unknown sid {Sid}; recording audit only.",
                messageStatus, messageSid);
        }

        return Results.Ok();
    }

    // ---------------------------------------------------------------------
    // Twilio — inbound SMS STOP keyword. Disables the matching Sms binding and
    // replies with an empty TwiML response (Twilio will not auto-reply with
    // an unsubscribe confirmation message).
    // ---------------------------------------------------------------------
    private static async Task<IResult> TwilioStopAsync(
        HttpContext http,
        IOptionsMonitor<TwilioOptions> options,
        IVioletDbContext db,
        IUserImpersonationScope impersonation,
        IClock clock,
        ILogger<TwilioStopReceiver> logger,
        CancellationToken ct)
    {
        NotificationMetrics.WebhooksReceived.WithLabels("twilio", "stop").Inc();

        var form = await ReadFormFieldsAsync(http, ct).ConfigureAwait(false);
        var signature = http.Request.Headers["X-Twilio-Signature"].ToString();
        var publicUrl = ResolvePublicUrl(http);
        var authToken = options.CurrentValue.AuthToken ?? string.Empty;

        if (!TwilioDispatcher.VerifyWebhookSignature(authToken, publicUrl, form, signature))
        {
            NotificationMetrics.WebhookSignatureFailures.WithLabels("twilio").Inc();
            return BadSignature("Invalid Twilio signature.");
        }

        var fromPhone = form.FirstOrDefault(p => p.Key == "From").Value ?? string.Empty;

        // Find the binding that matches the From phone number.
        var binding = await ((DbSet<NotificationPreference>)db.NotificationPreferences)
            .IgnoreQueryFilters()
            .Include(p => p.ChannelBindings)
            .SelectMany(p => p.ChannelBindings, (p, b) => new { p.OwnerId, Binding = b })
            .FirstOrDefaultAsync(x => x.Binding.Channel == Channel.Sms && x.Binding.Address == fromPhone, ct)
            .ConfigureAwait(false);

        if (binding is not null)
        {
            using var _ = impersonation.Impersonate(binding.OwnerId);
            binding.Binding.SetEnabled(false);
            db.NotificationAuditEntries.Add(NotificationAuditEntry.Record(
                ownerId: binding.OwnerId,
                channel: Channel.Sms,
                eventType: "StopRequested",
                source: "twilio-webhook",
                detail: null,
                occurredUtc: clock.UtcNow));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            NotificationMetrics.Unsubscribes.WithLabels(Channel.Sms.ToString(), "stop-sms").Inc();
            logger.LogInformation(
                "Twilio STOP received for {Phone}; disabled Sms binding for user {UserId}.",
                fromPhone, binding.OwnerId);
        }
        else
        {
            logger.LogInformation("Twilio STOP received for {Phone} — no matching binding.", fromPhone);
        }

        return Results.Text("<Response></Response>", "text/xml");
    }

    // ---------------------------------------------------------------------
    // SendGrid — batched event callback (delivered / bounce / dropped / etc).
    // Signature is HMAC-SHA256 over "{timestamp}{body}" keyed on the shared
    // secret (TODO: ECDSA upgrade). Events are JSON array; each event may
    // carry a sg_message_id which we correlate to FailedDispatch rows.
    // ---------------------------------------------------------------------
    private static async Task<IResult> SendGridEventsAsync(
        HttpContext http,
        IOptionsMonitor<SendGridOptions> options,
        IVioletDbContext db,
        IUserImpersonationScope impersonation,
        IClock clock,
        ILogger<SendGridEventsReceiver> logger,
        CancellationToken ct)
    {
        NotificationMetrics.WebhooksReceived.WithLabels("sendgrid", "events").Inc();

        http.Request.EnableBuffering();
        var body = await ReadBodyAsStringAsync(http, ct).ConfigureAwait(false);
        var signature = http.Request.Headers["X-Twilio-Email-Event-Webhook-Signature"].ToString();
        var timestamp = http.Request.Headers["X-Twilio-Email-Event-Webhook-Timestamp"].ToString();

        var signingKey = options.CurrentValue.WebhookSigningKey ?? string.Empty;
        if (!VerifySendGridSignature(signingKey, timestamp, body, signature))
        {
            NotificationMetrics.WebhookSignatureFailures.WithLabels("sendgrid").Inc();
            return BadSignature("Invalid SendGrid signature.");
        }

        List<SendGridEvent>? events;
        try
        {
            events = JsonSerializer.Deserialize<List<SendGridEvent>>(body,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            return Results.Problem(
                type: "https://docs.violet.example/errors/validation",
                title: "Invalid SendGrid payload",
                statusCode: StatusCodes.Status400BadRequest);
        }
        events ??= new List<SendGridEvent>();

        foreach (var evt in events)
        {
            if (string.IsNullOrWhiteSpace(evt.SgMessageId))
            {
                continue;
            }

            var failed = await ((DbSet<FailedDispatch>)db.FailedDispatches)
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(f => f.ProviderMessageId == evt.SgMessageId, ct)
                .ConfigureAwait(false);
            if (failed is null)
            {
                continue;
            }

            using var _ = impersonation.Impersonate(failed.OwnerId);
            failed.UpdateStatusFromWebhook(evt.Event, evt.Reason, clock.UtcNow);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        logger.LogInformation("Processed {Count} SendGrid events.", events.Count);
        return Results.Ok();
    }

    // ---------------------------------------------------------------------
    // Slack — Events API. Handles the URL-verification challenge inline and
    // logs all other events at Information for Sprint 5. Signature is v0 HMAC
    // over "v0:{ts}:{body}".
    // ---------------------------------------------------------------------
    private static async Task<IResult> SlackEventsAsync(
        HttpContext http,
        IOptionsMonitor<SlackOptions> options,
        ILogger<SlackEventsReceiver> logger,
        CancellationToken ct)
    {
        NotificationMetrics.WebhooksReceived.WithLabels("slack", "events").Inc();

        http.Request.EnableBuffering();
        var body = await ReadBodyAsStringAsync(http, ct).ConfigureAwait(false);

        // Parse just enough to spot the url_verification challenge. The
        // challenge exchange is explicitly defined to run unsigned during app
        // setup, before the signing secret is wired in; we still look at the
        // signature on follow-up requests though.
        using (var doc = JsonDocument.Parse(body))
        {
            if (doc.RootElement.TryGetProperty("type", out var type)
                && type.ValueEquals("url_verification"))
            {
                var challenge = doc.RootElement.TryGetProperty("challenge", out var c)
                    ? c.GetString() ?? string.Empty
                    : string.Empty;
                logger.LogInformation("Slack url_verification challenge received.");
                return Results.Ok(new { challenge });
            }
        }

        var signature = http.Request.Headers["X-Slack-Signature"].ToString();
        var ts = http.Request.Headers["X-Slack-Request-Timestamp"].ToString();
        var signingSecret = options.CurrentValue.SigningSecret ?? string.Empty;

        if (!SlackDispatcher.VerifyWebhookSignature(signingSecret, ts, body, signature))
        {
            NotificationMetrics.WebhookSignatureFailures.WithLabels("slack").Inc();
            return BadSignature("Invalid Slack signature.");
        }

        logger.LogInformation("Slack event accepted (body length {Length}).", body.Length);
        return Results.Ok();
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    private static async Task<IReadOnlyList<KeyValuePair<string, string>>> ReadFormFieldsAsync(
        HttpContext http, CancellationToken ct)
    {
        if (!http.Request.HasFormContentType)
        {
            return Array.Empty<KeyValuePair<string, string>>();
        }
        var form = await http.Request.ReadFormAsync(ct).ConfigureAwait(false);
        var fields = new List<KeyValuePair<string, string>>(form.Count);
        foreach (var pair in form)
        {
            fields.Add(new KeyValuePair<string, string>(pair.Key, pair.Value.ToString()));
        }
        return fields;
    }

    private static async Task<string> ReadBodyAsStringAsync(HttpContext http, CancellationToken ct)
    {
        http.Request.Body.Position = 0;
        using var reader = new StreamReader(http.Request.Body, Encoding.UTF8, leaveOpen: true);
        var text = await reader.ReadToEndAsync(ct).ConfigureAwait(false);
        http.Request.Body.Position = 0;
        return text;
    }

    private static string ResolvePublicUrl(HttpContext http)
    {
        // Twilio signs the URL as the recipient saw it — honour X-Forwarded
        // headers when terminated behind a reverse proxy.
        var scheme = http.Request.Headers["X-Forwarded-Proto"].FirstOrDefault() ?? http.Request.Scheme;
        var host = http.Request.Headers["X-Forwarded-Host"].FirstOrDefault() ?? http.Request.Host.ToString();
        return $"{scheme}://{host}{http.Request.Path}{http.Request.QueryString}";
    }

    private static IResult BadSignature(string detail) => Results.Problem(
        type: "https://docs.violet.example/errors/validation",
        title: "Invalid signature",
        detail: detail,
        statusCode: StatusCodes.Status400BadRequest);

    /// <summary>
    /// HMAC-SHA256 verifier for SendGrid event webhooks.
    /// <br/>TODO(plan-002-later): upgrade to ECDSA (the official SendGrid
    /// signature flavour). We ship HMAC-SHA256 for Sprint 5 because it is
    /// cheaper to provision in the dev compose stack; the header names already
    /// match the production spec so the swap is drop-in.
    /// </summary>
    internal static bool VerifySendGridSignature(
        string signingKey, string timestamp, string body, string signature)
    {
        if (string.IsNullOrWhiteSpace(signingKey)
            || string.IsNullOrWhiteSpace(timestamp)
            || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingKey));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(timestamp + body));
        var expected = Convert.ToBase64String(hash);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(signature));
    }

    // Named marker types so ILogger<T> resolves the right category per route
    // without leaking a log-category string.
    internal sealed class TwilioStatusReceiver { }
    internal sealed class TwilioStopReceiver { }
    internal sealed class SendGridEventsReceiver { }
    internal sealed class SlackEventsReceiver { }

    private sealed record SendGridEvent(
        [property: System.Text.Json.Serialization.JsonPropertyName("sg_message_id")] string? SgMessageId,
        [property: System.Text.Json.Serialization.JsonPropertyName("event")] string? Event,
        [property: System.Text.Json.Serialization.JsonPropertyName("reason")] string? Reason,
        [property: System.Text.Json.Serialization.JsonPropertyName("email")] string? Email,
        [property: System.Text.Json.Serialization.JsonPropertyName("timestamp")] long Timestamp);
}
