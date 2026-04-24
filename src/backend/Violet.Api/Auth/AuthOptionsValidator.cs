using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Violet.Api.Auth.Options;

namespace Violet.Api.Auth;

/// <summary>
/// Ensures auth bypass is impossible outside Development and always has a user id.
/// </summary>
public sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
{
    private readonly IHostEnvironment _environment;

    public AuthOptionsValidator(IHostEnvironment environment)
    {
        _environment = environment;
    }

    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        if (options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        if (!_environment.IsDevelopment())
        {
            return ValidateOptionsResult.Fail(
                "Auth:Enabled=false is supported only in the Development environment.");
        }

        if (options.DevelopmentUserId is null || options.DevelopmentUserId == Guid.Empty)
        {
            return ValidateOptionsResult.Fail(
                "Auth:DevelopmentUserId must be set when Auth:Enabled is false.");
        }

        return ValidateOptionsResult.Success;
    }
}
