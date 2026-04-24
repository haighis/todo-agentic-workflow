using System.ComponentModel.DataAnnotations;

namespace Violet.Api.Auth.Options;

/// <summary>
/// Auth0 — bound from <c>Auth:Auth0</c>. <see cref="ClientSecret"/>
/// should come from <c>Auth__Auth0__ClientSecret</c> or user-secrets, not
/// from committed configuration.
/// </summary>
public sealed class Auth0OAuthOptions
{
    public const string SectionName = "Auth:Auth0";

    /// <summary>Auth0 tenant host (e.g. <c>dev-xxx.us.auth0.com</c>).</summary>
    [Required(AllowEmptyStrings = false)]
    public string Domain { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string ClientId { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string ClientSecret { get; init; } = string.Empty;
}
