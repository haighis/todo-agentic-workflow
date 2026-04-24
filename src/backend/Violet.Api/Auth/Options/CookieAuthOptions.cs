using System.ComponentModel.DataAnnotations;

namespace Violet.Api.Auth.Options;

/// <summary>
/// Cookie-auth configuration bound from <c>Auth:Cookie</c>. Defaults come
/// straight from ADR-006 §Token / session model; individual deployments
/// only override where they must. <see cref="DataProtectionKeyPath"/> is
/// read in production so the API can decrypt cookies after pod restarts.
/// </summary>
public sealed class CookieAuthOptions
{
    public const string SectionName = "Auth:Cookie";

    /// <summary>Sliding absolute lifetime. Default 14 days per ADR-006.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "90.00:00:00")]
    public TimeSpan ExpireTimeSpan { get; init; } = TimeSpan.FromDays(14);

    /// <summary>Idle timeout (enforced by <c>OnValidatePrincipal</c>). Default 30 minutes.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "24:00:00")]
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromMinutes(30);

    /// <summary>Where the data-protection keys are persisted in production.</summary>
    public string? DataProtectionKeyPath { get; init; } = "/data/keys";
}
