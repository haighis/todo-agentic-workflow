using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Twilio SMS dispatcher. Plan-002 T7.
/// </summary>
/// <remarks>
/// <para>
/// Posts <c>application/x-www-form-urlencoded</c> directly to the Twilio REST
/// API instead of going through the Twilio SDK so the dispatcher can be
/// pointed at a WireMock server during tests via
/// <see cref="TwilioOptions.ApiBaseUrl"/>. The SDK is still pulled into the
/// solution for future helpers (TwiML response parsing, signature checks).
/// </para>
/// <para>
/// Sets the <c>Idempotency-Key</c> Twilio request header from
/// <see cref="OutboundMessage.IdempotencyKey"/> when supplied.
/// </para>
/// </remarks>
public sealed class TwilioDispatcher : IChannelDispatcher
{
    /// <summary>HTTP client name registered with <see cref="IHttpClientFactory"/>.</summary>
    public const string HttpClientName = "violet-twilio";

    private const string DefaultApiBaseUrl = "https://api.twilio.com";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<TwilioOptions> _options;
    private readonly ILogger<TwilioDispatcher> _logger;

    public TwilioDispatcher(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<TwilioOptions> options,
        ILogger<TwilioDispatcher> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Channel Channel => Channel.Sms;

    public async Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        if (string.IsNullOrWhiteSpace(options.AccountSid) || string.IsNullOrWhiteSpace(options.AuthToken))
        {
            return DispatchResult.Permanent("misconfigured", "Twilio credentials not configured.");
        }

        var baseUrl = string.IsNullOrWhiteSpace(options.ApiBaseUrl)
            ? DefaultApiBaseUrl : options.ApiBaseUrl.TrimEnd('/');
        var endpoint = $"{baseUrl}/2010-04-01/Accounts/{options.AccountSid}/Messages.json";

        var form = new List<KeyValuePair<string, string>>
        {
            new("To", message.Address),
            new("Body", Truncate(message.Body, 1600)),
        };
        if (!string.IsNullOrWhiteSpace(options.MessagingServiceSid))
        {
            form.Add(new("MessagingServiceSid", options.MessagingServiceSid));
        }
        else
        {
            form.Add(new("From", options.FromNumber));
        }

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new FormUrlEncodedContent(form),
        };
        var basicAuth = Convert.ToBase64String(
            Encoding.ASCII.GetBytes($"{options.AccountSid}:{options.AuthToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basicAuth);
        if (!string.IsNullOrWhiteSpace(message.IdempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", message.IdempotencyKey);
        }

        try
        {
            using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
            var status = (int)response.StatusCode;

            if (status is >= 200 and < 300)
            {
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var sid = ExtractSid(body);
                return DispatchResult.Ok(sid);
            }
            if (status == 429)
            {
                var retryAfter = response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0;
                return DispatchResult.Transient("20429", "Twilio rate-limited.", (int)retryAfter);
            }
            if (status >= 500)
            {
                return DispatchResult.Transient(status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"Twilio {status}.");
            }
            return DispatchResult.Permanent(status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"Twilio {status}.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "Twilio request failed; treating as transient.");
            return DispatchResult.Transient("network", ex.Message);
        }
    }

    private static string Truncate(string value, int max)
        => value.Length <= max ? value : value[..max];

    private static string? ExtractSid(string body)
    {
        // Cheap JSON scrape — avoids pulling Newtonsoft / extra allocations
        // for one field. Twilio returns `"sid":"SMxxxx"` near the top.
        const string token = "\"sid\":\"";
        var idx = body.IndexOf(token, StringComparison.Ordinal);
        if (idx < 0) { return null; }
        var start = idx + token.Length;
        var end = body.IndexOf('"', start);
        return end < 0 ? null : body[start..end];
    }

    /// <summary>
    /// Verifies a Twilio inbound-webhook signature. Plan-002 T17.
    /// </summary>
    /// <remarks>
    /// Twilio signs the request URL plus the sorted form parameters with
    /// HMAC-SHA1 of the auth token; the result is base64-encoded in the
    /// <c>X-Twilio-Signature</c> header. Exposed for plan-002 Phase 4
    /// webhook endpoints.
    /// </remarks>
    public static bool VerifyWebhookSignature(
        string authToken,
        string requestUrl,
        IEnumerable<KeyValuePair<string, string>> formFields,
        string signature)
    {
        if (string.IsNullOrWhiteSpace(authToken)
            || string.IsNullOrWhiteSpace(requestUrl)
            || string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }
        var sb = new StringBuilder(requestUrl);
        foreach (var pair in formFields.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            sb.Append(pair.Key).Append(pair.Value);
        }
        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(authToken));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
        var expected = Convert.ToBase64String(hash);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected),
            Encoding.ASCII.GetBytes(signature));
    }
}
