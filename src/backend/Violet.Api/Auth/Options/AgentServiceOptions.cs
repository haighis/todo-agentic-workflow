using System.ComponentModel.DataAnnotations;

namespace Violet.Api.Auth.Options;

/// <summary>
/// Configuration for the agent sidecar's bearer-token authentication scheme.
/// Bound from <c>Auth:AgentService</c>; <see cref="Token"/> must come from
/// the env var <c>AGENT_SERVICE_TOKEN</c>. During rotation, the operator
/// populates <see cref="TokenNext"/> (mapped to <c>AGENT_SERVICE_TOKEN_NEXT</c>)
/// so requests signed with either token succeed while the agent sidecar rolls
/// its pods. ADR-006 §Agent sidecar authentication; plan-006 T32 + runbook.
/// </summary>
/// <remarks>
/// Development ships with a sentinel value (see <c>appsettings.Development.json</c>)
/// so the API can boot without provisioning a real token. Staging/Production
/// MUST set a 32-byte base64 value or startup fails (<see cref="ValidateOnStart"/>).
/// </remarks>
public sealed class AgentServiceOptions
{
    public const string SectionName = "Auth:AgentService";

    /// <summary>Primary bearer token. Minimum 32 characters.</summary>
    [Required(AllowEmptyStrings = false)]
    [MinLength(32)]
    public string Token { get; init; } = string.Empty;

    /// <summary>
    /// Optional rotation-window "next" token. Requests bearing this value
    /// also authenticate successfully; clear once <see cref="Token"/> has
    /// been promoted on both pods. Not validated for length when absent.
    /// </summary>
    public string? TokenNext { get; init; }
}
