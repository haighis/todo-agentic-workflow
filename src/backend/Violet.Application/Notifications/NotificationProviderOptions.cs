using System.ComponentModel.DataAnnotations;

namespace Violet.Application.Notifications;

/// <summary>
/// SendGrid provider configuration. Plan-002 T3.
/// </summary>
/// <remarks>
/// Bound from the <c>Notifications:SendGrid</c> configuration section. Empty
/// string sentinels are accepted in Development and Test (so a fresh clone
/// boots without real credentials); production hosts surface a startup error
/// from <c>ValidateDataAnnotations</c> when any required field is missing.
/// </remarks>
public sealed class SendGridOptions
{
    public const string SectionName = "Notifications:SendGrid";

    /// <summary>SendGrid API key.</summary>
    [Required(AllowEmptyStrings = true)]
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Sender email address — must be a verified SendGrid sender.</summary>
    [Required(AllowEmptyStrings = true)]
    public string FromEmail { get; set; } = string.Empty;

    /// <summary>Display name shown next to the from address.</summary>
    [Required(AllowEmptyStrings = true)]
    public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// Map of internal template id → SendGrid Dynamic Template id. The
    /// dispatcher passes the SendGrid id straight through; if the lookup
    /// misses, the dispatcher falls back to inline subject + body rendering.
    /// </summary>
    public Dictionary<string, string> TemplateIds { get; set; } = new();

    /// <summary>
    /// Shared-secret used to verify the inbound event webhook signature.
    /// TODO(plan-002-later): upgrade to ECDSA (SendGrid's official signature
    /// flavour). Sprint 5 implements the HMAC-SHA256 variant — same headers,
    /// simpler to provision in the dev docker-compose stack.
    /// </summary>
    public string WebhookSigningKey { get; set; } = string.Empty;
}

/// <summary>
/// Slack provider configuration. Plan-002 T3.
/// </summary>
public sealed class SlackOptions
{
    public const string SectionName = "Notifications:Slack";

    [Required(AllowEmptyStrings = true)]
    public string ClientId { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true)]
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>HMAC signing secret for inbound webhook verification.</summary>
    [Required(AllowEmptyStrings = true)]
    public string SigningSecret { get; set; } = string.Empty;

    /// <summary>OAuth callback URL registered with the Slack app.</summary>
    [Required(AllowEmptyStrings = true)]
    public string RedirectUri { get; set; } = string.Empty;

    /// <summary>Default OAuth scopes requested at install time.</summary>
    public string DefaultScopes { get; set; } = "chat:write,users.profile:read";

    /// <summary>
    /// Override base URL for the Slack Web API — used by integration tests to
    /// point at a WireMock server. Production leaves this empty and the
    /// dispatcher uses <c>https://slack.com/api</c>.
    /// </summary>
    public string ApiBaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Twilio provider configuration. Plan-002 T3.
/// </summary>
public sealed class TwilioOptions
{
    public const string SectionName = "Notifications:Twilio";

    [Required(AllowEmptyStrings = true)]
    public string AccountSid { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true)]
    public string AuthToken { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true)]
    public string FromNumber { get; set; } = string.Empty;

    /// <summary>
    /// Optional Messaging Service SID. When set the dispatcher uses it instead
    /// of the From number — required for short-code or US A2P 10DLC traffic.
    /// </summary>
    public string? MessagingServiceSid { get; set; }

    /// <summary>
    /// Override base URL for the Twilio REST API. Tests point this at a
    /// WireMock server; production uses <c>https://api.twilio.com</c>.
    /// </summary>
    public string ApiBaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Agent-sidecar HTTP client configuration. Plan-002 T23.
/// </summary>
public sealed class AgentSidecarOptions
{
    public const string SectionName = "Notifications:AgentSidecar";

    /// <summary>Base URL for the agent service (e.g. http://agent:8080).</summary>
    [Required(AllowEmptyStrings = true)]
    public string BaseUrl { get; set; } = string.Empty;
}
