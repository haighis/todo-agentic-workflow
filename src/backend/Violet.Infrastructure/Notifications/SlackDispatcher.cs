using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Slack dispatcher posting to <c>chat.postMessage</c>. Plan-002 T6.
/// </summary>
/// <remarks>
/// <para><b>Address-field interpretation (Sprint 4 MVP):</b></para>
/// <para>
/// The user's <c>ChannelBinding.Address</c> for <see cref="Channel.Slack"/>
/// carries a <c>"&lt;bot-token&gt;|&lt;channel-id&gt;"</c> tuple — the per-user OAuth
/// bot token (xoxb-...) on the left, the Slack channel id (typically the
/// recipient's own DM id) on the right. Sprint 5 (plan-002 Phase 4) replaces
/// this with a dedicated <c>ChannelBinding.ProviderToken</c> encrypted column;
/// for Sprint 4 the simpler tuple keeps the storage migration deferred while
/// still letting tests exercise the full dispatch surface.
/// </para>
/// <para>
/// Failures are mapped per the ADR rules: <c>token_revoked</c> /
/// <c>account_inactive</c> / 403 → permanent; <c>ratelimited</c> /
/// <c>Retry-After</c> → transient; 5xx / network → transient.
/// </para>
/// </remarks>
public sealed class SlackDispatcher : IChannelDispatcher
{
    /// <summary>
    /// HTTP client name registered with <see cref="IHttpClientFactory"/>.
    /// Composition root creates the client and configures the base address.
    /// </summary>
    public const string HttpClientName = "violet-slack";

    private const string DefaultApiBaseUrl = "https://slack.com/api";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<SlackOptions> _options;
    private readonly ILogger<SlackDispatcher> _logger;

    public SlackDispatcher(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<SlackOptions> options,
        ILogger<SlackDispatcher> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Channel Channel => Channel.Slack;

    public async Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
    {
        var (token, channelId) = SplitAddress(message.Address);
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(channelId))
        {
            return DispatchResult.Permanent("bad_address",
                "Slack address must be 'token|channelId'.");
        }

        var options = _options.CurrentValue;
        var baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
            ? DefaultApiBaseUrl : options.ApiBaseUrl.TrimEnd('/');

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat.postMessage")
        {
            Content = JsonContent.Create(new
            {
                channel = channelId,
                text = message.Body,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (!string.IsNullOrWhiteSpace(message.IdempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("X-Idempotency-Key", message.IdempotencyKey);
        }

        try
        {
            using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
            var status = (int)response.StatusCode;

            if (status == 403)
            {
                return DispatchResult.Permanent("403", "Slack returned 403; binding likely revoked.");
            }
            if (status == 429)
            {
                var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds
                    ?? (double?)response.Headers.RetryAfter?.Date?.Subtract(DateTimeOffset.UtcNow).TotalSeconds
                    ?? 0;
                return DispatchResult.Transient("ratelimited", "Slack rate-limited.",
                    (int)Math.Max(0, retryAfter));
            }
            if (status >= 500)
            {
                return DispatchResult.Transient(status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"Slack {status}.");
            }

            // Slack returns 200 even for logical errors — `ok: false` plus an `error` code.
            var payload = await response.Content
                .ReadFromJsonAsync<SlackResponse>(cancellationToken: ct).ConfigureAwait(false);
            if (payload is null)
            {
                return DispatchResult.Transient("empty_response", "Slack returned no body.");
            }
            if (payload.Ok)
            {
                return DispatchResult.Ok(payload.Ts);
            }
            return ClassifySlackError(payload.Error ?? "unknown_error");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Slack request failed; treating as transient.");
            return DispatchResult.Transient("network", ex.Message);
        }
    }

    private static DispatchResult ClassifySlackError(string error) => error switch
    {
        "token_revoked" or "account_inactive" or "invalid_auth" or "not_authed"
            => DispatchResult.Permanent(error, $"Slack {error}; binding must be re-authorised."),
        "ratelimited"
            => DispatchResult.Transient(error, "Slack rate-limited."),
        _ => DispatchResult.Permanent(error, $"Slack rejected the send: {error}."),
    };

    private static (string Token, string ChannelId) SplitAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
        {
            return (string.Empty, string.Empty);
        }
        var pipe = address.IndexOf('|');
        return pipe < 0
            ? (string.Empty, address)
            : (address[..pipe], address[(pipe + 1)..]);
    }

    /// <summary>
    /// Verifies a Slack inbound webhook signature per the v0 spec
    /// (<c>v0=hex-hmac-sha256(signing_secret, "v0:" + timestamp + ":" + body)</c>).
    /// Plan-002 T16 — exposed for plan-002 Phase 4 webhook endpoints.
    /// </summary>
    /// <param name="signingSecret">The Slack-issued signing secret.</param>
    /// <param name="timestamp">The <c>X-Slack-Request-Timestamp</c> header value.</param>
    /// <param name="body">The raw request body, exactly as received.</param>
    /// <param name="signature">The <c>X-Slack-Signature</c> header value (e.g. <c>v0=...</c>).</param>
    public static bool VerifyWebhookSignature(
        string signingSecret, string timestamp, string body, string signature)
    {
        if (string.IsNullOrWhiteSpace(signingSecret)
            || string.IsNullOrWhiteSpace(timestamp)
            || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }
        var basestring = $"v0:{timestamp}:{body}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(signingSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(basestring));
        var expected = "v0=" + Convert.ToHexString(hash).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(signature));
    }

    private sealed record SlackResponse(
        [property: System.Text.Json.Serialization.JsonPropertyName("ok")] bool Ok,
        [property: System.Text.Json.Serialization.JsonPropertyName("error")] string? Error,
        [property: System.Text.Json.Serialization.JsonPropertyName("ts")] string? Ts);
}
