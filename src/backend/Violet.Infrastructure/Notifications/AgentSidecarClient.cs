using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Violet.Application.Notifications;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// HTTP-backed <see cref="IAgentSidecarClient"/>. Plan-002 T23.
/// </summary>
/// <remarks>
/// Reads the bearer token directly from the <c>AGENT_SERVICE_TOKEN</c>
/// environment variable so the recurring jobs (which run outside any HTTP
/// scope) don't need to pull the token through the cookie-auth options
/// surface. The base URL comes from <see cref="AgentSidecarOptions.BaseUrl"/>.
/// </remarks>
public sealed class AgentSidecarClient : IAgentSidecarClient
{
    /// <summary>
    /// Header name expected by the AgentService bearer scheme; matches
    /// <c>AgentServiceAuthenticationHandler.ActingUserHeader</c> in the API
    /// project (kept as a literal here to avoid a project reference).
    /// </summary>
    public const string ActingUserHeader = "X-Acting-User-Id";

    /// <summary>HTTP client name registered with <see cref="IHttpClientFactory"/>.</summary>
    public const string HttpClientName = "violet-agent-sidecar";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<AgentSidecarOptions> _options;
    private readonly ILogger<AgentSidecarClient> _logger;

    public AgentSidecarClient(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<AgentSidecarOptions> options,
        ILogger<AgentSidecarClient> logger)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task PostAsync(string path, Guid actingUserId, object? payload, CancellationToken ct)
    {
        var baseUrl = _options.CurrentValue.BaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            _logger.LogDebug("Agent sidecar base URL not configured; skipping POST {Path}.", path);
            return;
        }
        var token = Environment.GetEnvironmentVariable("AGENT_SERVICE_TOKEN") ?? string.Empty;

        using var client = _httpClientFactory.CreateClient(HttpClientName);
        var url = $"{baseUrl.TrimEnd('/')}{(path.StartsWith('/') ? path : "/" + path)}";

        using var content = payload is null
            ? new StringContent("{}", System.Text.Encoding.UTF8, "application/json")
            : (HttpContent)JsonContent.Create(payload);
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        request.Headers.TryAddWithoutValidation(ActingUserHeader, actingUserId.ToString());

        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Agent sidecar POST {Path} for user {UserId} returned {Status}.",
                path, actingUserId, (int)response.StatusCode);
        }
    }
}
