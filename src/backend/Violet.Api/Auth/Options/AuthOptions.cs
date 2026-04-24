namespace Violet.Api.Auth.Options;

/// <summary>
/// Top-level authentication switches under the <c>Auth</c> configuration
/// section (alongside <c>Auth0</c>, <c>Cookie</c>, etc.).
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Default user id when <see cref="Enabled"/> is <c>false</c> in Development
    /// and <see cref="DevelopmentUserId"/> is not set in configuration.
    /// </summary>
    public static readonly Guid DefaultDevelopmentUserId =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <summary>
    /// When <c>false</c> (Development only), OAuth/cookies are skipped and every
    /// request is treated as the user given by <see cref="DevelopmentUserId"/>.
    /// Set via <c>Auth:Enabled</c>, <c>AUTH_ENABLED</c>, or <c>Auth__Enabled</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// When <see cref="Enabled"/> is false, defaults to <see cref="DefaultDevelopmentUserId"/>
    /// if omitted. That row is seeded on startup when auth is disabled.
    /// </summary>
    public Guid? DevelopmentUserId { get; set; }
}
