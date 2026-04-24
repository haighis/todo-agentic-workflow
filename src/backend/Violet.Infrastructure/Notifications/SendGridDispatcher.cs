using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SendGrid;
using SendGrid.Helpers.Mail;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// SendGrid-backed email dispatcher. Plan-002 T5.
/// </summary>
/// <remarks>
/// Builds a <see cref="SendGridMessage"/> using the configured Dynamic Template
/// id (from <see cref="SendGridOptions.TemplateIds"/>); falls back to inline
/// subject + plain-text body when no template id is mapped. Maps the
/// SendGrid response status to a <see cref="DispatchResult"/>:
/// <list type="bullet">
///   <item>2xx → <see cref="DispatchResult.Ok"/> with the X-Message-Id header.</item>
///   <item>429 → transient, with the provider's Retry-After.</item>
///   <item>5xx → transient, no retry hint.</item>
///   <item>everything else → permanent.</item>
/// </list>
/// Sets <c>X-Message-Id</c> to <see cref="OutboundMessage.IdempotencyKey"/>
/// when supplied so SendGrid de-duplicates retries.
/// </remarks>
public sealed class SendGridDispatcher : IChannelDispatcher
{
    private readonly ISendGridClient _client;
    private readonly IOptionsMonitor<SendGridOptions> _options;
    private readonly ILogger<SendGridDispatcher> _logger;

    public SendGridDispatcher(
        ISendGridClient client,
        IOptionsMonitor<SendGridOptions> options,
        ILogger<SendGridDispatcher> logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Channel Channel => Channel.Email;

    public async Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
    {
        var options = _options.CurrentValue;
        var msg = new SendGridMessage
        {
            From = new EmailAddress(options.FromEmail, options.FromName),
            Subject = message.Subject,
        };
        msg.AddTo(new EmailAddress(message.Address));

        if (options.TemplateIds.TryGetValue(message.TemplateId, out var sendGridTemplateId)
            && !string.IsNullOrWhiteSpace(sendGridTemplateId))
        {
            msg.SetTemplateId(sendGridTemplateId);
            if (message.TemplateData.Count > 0)
            {
                msg.SetTemplateData(message.TemplateData);
            }
        }
        else
        {
            msg.AddContent(MimeType.Text, message.Body);
        }

        if (!string.IsNullOrWhiteSpace(message.IdempotencyKey))
        {
            msg.AddHeader("X-Message-Id", message.IdempotencyKey);
        }

        try
        {
            var response = await _client.SendEmailAsync(msg, ct).ConfigureAwait(false);
            var providerId = response.Headers?.TryGetValues("X-Message-Id", out var v) == true
                ? string.Join(",", v) : message.IdempotencyKey;
            var status = (int)response.StatusCode;

            if (status is >= 200 and < 300)
            {
                return DispatchResult.Ok(providerId);
            }
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retryAfter = TryReadRetryAfter(response);
                return DispatchResult.Transient("429", "SendGrid rate-limited.", retryAfter);
            }
            if (status >= 500)
            {
                return DispatchResult.Transient(status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"SendGrid {status}.");
            }
            return DispatchResult.Permanent(status.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"SendGrid {status}.");
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "SendGrid request failed; treating as transient.");
            return DispatchResult.Transient("network", ex.Message);
        }
    }

    private static int TryReadRetryAfter(Response response)
    {
        if (response.Headers is null)
        {
            return 0;
        }
        if (!response.Headers.TryGetValues("Retry-After", out var values))
        {
            return 0;
        }
        var raw = values.FirstOrDefault();
        return int.TryParse(raw, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : 0;
    }
}
