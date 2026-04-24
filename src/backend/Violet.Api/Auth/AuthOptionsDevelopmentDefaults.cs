using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Violet.Api.Auth.Options;

namespace Violet.Api.Auth;

/// <summary>
/// When auth is disabled in Development and no user id is configured, apply the
/// well-known <see cref="AuthOptions.DefaultDevelopmentUserId"/> so
/// <c>Auth:Enabled=false</c> alone is enough.
/// </summary>
public sealed class AuthOptionsDevelopmentDefaults : IPostConfigureOptions<AuthOptions>
{
    private readonly IHostEnvironment _environment;

    public AuthOptionsDevelopmentDefaults(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public void PostConfigure(string? name, AuthOptions options)
    {
        if (options.Enabled || !_environment.IsDevelopment())
        {
            return;
        }

        if (options.DevelopmentUserId is null || options.DevelopmentUserId == Guid.Empty)
        {
            options.DevelopmentUserId = AuthOptions.DefaultDevelopmentUserId;
        }
    }
}
