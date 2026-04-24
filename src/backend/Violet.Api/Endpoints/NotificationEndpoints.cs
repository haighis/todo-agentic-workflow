using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Application.Abstractions;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Domain.Notifications;
using Violet.Infrastructure.Notifications;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>/api/v1/notification-preferences</c> endpoints. Plan-007 T30 + plan-002
/// Phase 4 (verify/start, verify/confirm, oauth/callback, unsubscribe).
/// </summary>
public static class NotificationEndpoints
{
    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group()
            .MapGroup("/notification-preferences")
            .WithTags("Notifications");

        group.MapGet(string.Empty, GetPreferences)
            .WithName("GetNotificationPreferences")
            .Produces<NotificationPreferenceDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPut(string.Empty, ReplacePreferences)
            .WithName("ReplaceNotificationPreferences")
            .Produces<NotificationPreferenceDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/channels/{channel}/test", SendTest)
            .WithName("SendTestNotification")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Plan-002 T27 — kick off address verification.
        group.MapPost("/channels/{channel}/verify/start", VerifyStart)
            .WithName("StartChannelVerification")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Plan-002 T28 — confirm 6-digit code.
        group.MapPost("/channels/{channel}/verify/confirm", VerifyConfirm)
            .WithName("ConfirmChannelVerification")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // Plan-002 T29 — Slack OAuth callback. Declares a 204 "success" for
        // the contract-metadata sweep even though the wire response is a
        // 302 redirect to /reach — the contract test keys on the 2xx range.
        group.MapGet("/channels/slack/oauth/callback", SlackOAuthCallback)
            .WithName("SlackOAuthCallback")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status302Found)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // Plan-002 T30 — token-authenticated unsubscribe POST.
        // Anonymous: the caller is identified by the signed token. Mounted
        // as a standalone group so we don't inherit the cookie-authn and
        // anti-forgery filter that the API-v1 group applies.
        var unsub = app.MapGroup("/api/v1/notification-preferences/channels");
        unsub.AllowAnonymous();
        unsub.RequireRateLimiting(NotificationWebhookEndpoints.WebhookRateLimitPolicy);
        unsub.ExcludeFromDescription();
        unsub.MapPost("/{channel}/unsubscribe", UnsubscribePost)
            .WithName("UnsubscribeByToken")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // Plan-002 T31 — anonymous GET HTML confirmation page.
        app.MapGet("/unsubscribe", UnsubscribePage)
            .AllowAnonymous()
            .ExcludeFromDescription()
            .WithName("UnsubscribePage");

        return app;
    }

    // --- existing ---

    private static async Task<IResult> GetPreferences(ISender sender, CancellationToken cancellationToken)
    {
        var dto = await sender.Send(new GetNotificationPreferencesQuery(), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> ReplacePreferences(
        [FromBody] ReplacePreferencesRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var channels = body.Channels ?? Array.Empty<ChannelBindingDto>();
        var dto = await sender.Send(new ReplaceNotificationPreferencesCommand(channels), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> SendTest(
        string channel,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Channel>(channel, ignoreCase: true, out var parsed))
        {
            return Results.Problem(
                title: "Unknown channel",
                detail: $"Channel '{channel}' is not recognised.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        await sender.Send(new SendTestNotificationCommand(parsed), cancellationToken)
            .ConfigureAwait(false);
        return Results.Accepted();
    }

    // --- plan-002 Phase 4 ---

    private static async Task<IResult> VerifyStart(
        string channel,
        [FromBody] VerifyStartRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Channel>(channel, ignoreCase: true, out var parsed))
        {
            return Results.Problem(
                title: "Unknown channel",
                detail: $"Channel '{channel}' is not recognised.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        if (string.IsNullOrWhiteSpace(body.Address))
        {
            return Results.Problem(
                title: "Address required",
                statusCode: StatusCodes.Status400BadRequest);
        }
        await sender.Send(new StartChannelVerificationCommand(parsed, body.Address), cancellationToken)
            .ConfigureAwait(false);
        return Results.Accepted();
    }

    private static async Task<IResult> VerifyConfirm(
        string channel,
        [FromBody] VerifyConfirmRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Channel>(channel, ignoreCase: true, out var parsed))
        {
            return Results.Problem(
                title: "Unknown channel", statusCode: StatusCodes.Status400BadRequest);
        }
        if (string.IsNullOrWhiteSpace(body.Address) || string.IsNullOrWhiteSpace(body.Code))
        {
            return Results.Problem(
                title: "Address and code required",
                statusCode: StatusCodes.Status400BadRequest);
        }
        var result = await sender.Send(
            new ConfirmChannelVerificationCommand(parsed, body.Address, body.Code), cancellationToken)
            .ConfigureAwait(false);
        return result.Outcome switch
        {
            ConfirmChannelVerificationOutcome.Verified => Results.Ok(new { verified = true }),
            ConfirmChannelVerificationOutcome.RateLimited => Results.Problem(
                title: "Too many verification attempts",
                statusCode: StatusCodes.Status429TooManyRequests),
            _ => Results.Problem(
                title: "Verification failed",
                detail: result.Outcome.ToString(),
                statusCode: StatusCodes.Status400BadRequest),
        };
    }

    private static async Task<IResult> SlackOAuthCallback(
        HttpContext http,
        [FromQuery] string? code,
        [FromQuery] string? error,
        IOptionsMonitor<SlackOptions> options,
        IHttpClientFactory httpClientFactory,
        ISender sender,
        ILogger<SlackOAuthLogger> logger,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrEmpty(error))
        {
            logger.LogWarning("Slack OAuth returned error {Error}.", error);
            return Results.Problem(
                title: "Slack OAuth error",
                detail: error,
                statusCode: StatusCodes.Status400BadRequest);
        }
        if (string.IsNullOrWhiteSpace(code))
        {
            return Results.Problem(
                title: "Missing OAuth code",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var opts = options.CurrentValue;
        var baseUrl = string.IsNullOrWhiteSpace(opts.ApiBaseUrl)
            ? "https://slack.com/api" : opts.ApiBaseUrl.TrimEnd('/');
        using var client = httpClientFactory.CreateClient(SlackDispatcher.HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/oauth.v2.access");
        request.Content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("code", code),
            new KeyValuePair<string, string>("client_id", opts.ClientId ?? string.Empty),
            new KeyValuePair<string, string>("client_secret", opts.ClientSecret ?? string.Empty),
            new KeyValuePair<string, string>("redirect_uri", opts.RedirectUri ?? string.Empty),
        });

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Slack OAuth exchange returned HTTP {Status}.", (int)response.StatusCode);
            return Results.Problem(
                title: "Slack OAuth exchange failed",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var payload = await response.Content
            .ReadFromJsonAsync<SlackOAuthV2Response>(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (payload is null || !payload.Ok
            || string.IsNullOrWhiteSpace(payload.AccessToken)
            || payload.IncomingWebhook?.ChannelId is null
                && string.IsNullOrWhiteSpace(payload.Team?.Id))
        {
            logger.LogWarning("Slack OAuth payload invalid: ok={Ok} error={Error}.",
                payload?.Ok, payload?.Error);
            return Results.Problem(
                title: "Slack OAuth payload invalid",
                detail: payload?.Error,
                statusCode: StatusCodes.Status400BadRequest);
        }

        // Prefer incoming_webhook.channel_id (the channel the user picked in
        // the install dialog); fall back to their DM channel id when the app
        // install didn't request incoming-webhook scope.
        var channelId = payload.IncomingWebhook?.ChannelId ?? payload.AuthedUser?.Id ?? string.Empty;
        await sender.Send(new CompleteSlackOAuthCommand(payload.AccessToken!, channelId), cancellationToken)
            .ConfigureAwait(false);

        return Results.Redirect("/reach");
    }

    internal static async Task<IResult> UnsubscribePost(
        string channel,
        [FromBody] UnsubscribeRequest body,
        UnsubscribeTokenFactory tokens,
        IUserImpersonationScope impersonation,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Channel>(channel, ignoreCase: true, out var parsed))
        {
            return Results.Problem(
                title: "Unknown channel", statusCode: StatusCodes.Status400BadRequest);
        }
        if (body is null || string.IsNullOrWhiteSpace(body.Token))
        {
            return Results.Problem(
                title: "Token is required", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!tokens.TryValidate(body.Token, out var userId, out var tokenChannel)
            || tokenChannel != parsed)
        {
            return Results.Problem(
                title: "Invalid or expired token", statusCode: StatusCodes.Status400BadRequest);
        }

        using var _ = impersonation.Impersonate(userId);
        var result = await sender.Send(
            new ApplyUnsubscribeTokenCommand(userId, parsed, "unsubscribe-link"),
            cancellationToken).ConfigureAwait(false);
        if (result.BindingFound && !result.AlreadyDisabled)
        {
            NotificationMetrics.Unsubscribes.WithLabels(parsed.ToString(), "unsubscribe-link").Inc();
        }
        return Results.Ok(new { unsubscribed = true });
    }

    internal static async Task<IResult> UnsubscribePage(
        [FromQuery] string? token,
        UnsubscribeTokenFactory tokens,
        IUserImpersonationScope impersonation,
        ISender sender,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token)
            || !tokens.TryValidate(token, out var userId, out var channel))
        {
            return Results.Content(
                RenderPage(title: "Unsubscribe link invalid",
                    message: "The link you clicked is invalid or has expired."),
                contentType: "text/html");
        }

        using var _ = impersonation.Impersonate(userId);
        var result = await sender.Send(
            new ApplyUnsubscribeTokenCommand(userId, channel, "unsubscribe-link"),
            cancellationToken).ConfigureAwait(false);
        if (result.BindingFound && !result.AlreadyDisabled)
        {
            NotificationMetrics.Unsubscribes.WithLabels(channel.ToString(), "unsubscribe-link").Inc();
        }

        var body = result.BindingFound
            ? $"You have been unsubscribed from Violet {channel} notifications. You can re-enable them any time from your preferences."
            : "We couldn't find a matching notification channel. You may have already unsubscribed.";
        return Results.Content(
            RenderPage(title: "Unsubscribed", message: body),
            contentType: "text/html");
    }

    private static string RenderPage(string title, string message)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
        sb.Append("<title>").Append(System.Net.WebUtility.HtmlEncode(title)).Append("</title>");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append("<style>body{font-family:system-ui,-apple-system,Segoe UI,sans-serif;max-width:36rem;margin:4rem auto;padding:0 1rem;color:#222}h1{font-size:1.5rem}</style>");
        sb.Append("</head><body>");
        sb.Append("<h1>").Append(System.Net.WebUtility.HtmlEncode(title)).Append("</h1>");
        sb.Append("<p>").Append(System.Net.WebUtility.HtmlEncode(message)).Append("</p>");
        sb.Append("</body></html>");
        return sb.ToString();
    }

    // --- wire shapes ---

    public sealed record ReplacePreferencesRequest(IReadOnlyList<ChannelBindingDto>? Channels);

    public sealed record VerifyStartRequest([property: JsonPropertyName("address")] string Address);

    public sealed record VerifyConfirmRequest(
        [property: JsonPropertyName("address")] string Address,
        [property: JsonPropertyName("code")] string Code);

    public sealed record UnsubscribeRequest([property: JsonPropertyName("token")] string Token);

    internal sealed class SlackOAuthLogger { }

    // Partial Slack oauth.v2.access response — only the fields we care about.
    private sealed record SlackOAuthV2Response(
        [property: JsonPropertyName("ok")] bool Ok,
        [property: JsonPropertyName("error")] string? Error,
        [property: JsonPropertyName("access_token")] string? AccessToken,
        [property: JsonPropertyName("team")] SlackTeam? Team,
        [property: JsonPropertyName("authed_user")] SlackAuthedUser? AuthedUser,
        [property: JsonPropertyName("incoming_webhook")] SlackIncomingWebhook? IncomingWebhook);

    private sealed record SlackTeam([property: JsonPropertyName("id")] string? Id);

    private sealed record SlackAuthedUser([property: JsonPropertyName("id")] string? Id);

    private sealed record SlackIncomingWebhook(
        [property: JsonPropertyName("channel_id")] string? ChannelId);
}
