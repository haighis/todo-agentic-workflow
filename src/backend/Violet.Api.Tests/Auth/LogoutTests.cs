using System.Net;
using System.Net.Http.Headers;
using FluentAssertions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-006 T31: <c>POST /auth/logout</c> with a valid anti-forgery token
/// clears the session cookie and subsequent <c>/auth/me</c> returns 401.
/// </summary>
/// <remarks>
/// Uses the test-only <c>/__test__/sign-in-cookie</c> backdoor to plant the
/// initial cookie without running the full OAuth round trip. AF tokens are
/// minted via <see cref="IAntiforgery"/> out of the hosted <see cref="IServiceProvider"/>
/// so the request carries a valid pair.
/// </remarks>
public class LogoutTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public LogoutTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Logout_Clears_Cookie_And_Subsequent_Me_Returns401()
    {
        var userId = Guid.NewGuid();
        using var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true,
        });

        // Sign in via the test-only backdoor; harvest the session cookie
        // from the response so we can combine it with the AF cookie later.
        string? sessionCookiePair = null;
        using (var signInResponse = await client.PostAsync(
            $"/__test__/sign-in-cookie?userId={userId}", content: null))
        {
            signInResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
            if (signInResponse.Headers.TryGetValues("Set-Cookie", out var signInCookies))
            {
                foreach (var raw in signInCookies)
                {
                    if (raw.StartsWith(".AspNetCore.Cookies=", StringComparison.OrdinalIgnoreCase))
                    {
                        var semi = raw.IndexOf(';', StringComparison.Ordinal);
                        sessionCookiePair = semi >= 0 ? raw[..semi] : raw;
                        break;
                    }
                }
            }
        }

        // Mint a matching AF cookie/token pair bound to the same user so the
        // antiforgery validator doesn't reject it as "meant for a different user".
        var (afCookie, afToken) = MintAntiforgeryPair(userId);

        // Build a single Cookie header on the logout request that carries both
        // the session cookie (otherwise /auth/logout 401s) and the AF cookie
        // (otherwise the antiforgery validator 400s). Manual Cookie header on
        // DefaultRequestHeaders would override the container; put it on the
        // request instead.
        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        var cookieParts = new List<string>();
        if (sessionCookiePair is not null)
        {
            cookieParts.Add(sessionCookiePair);
        }
        if (afCookie is not null)
        {
            cookieParts.Add($"{afCookie.Value.Key}={afCookie.Value.Value}");
        }
        if (cookieParts.Count > 0)
        {
            logoutRequest.Headers.Add("Cookie", string.Join("; ", cookieParts));
        }
        if (afToken is not null)
        {
            logoutRequest.Headers.Add("RequestVerificationToken", afToken);
        }
        using var logoutResponse = await client.SendAsync(logoutRequest);

        // Either 204 (happy path) — success of logout — OR 400 if the AF token
        // mint path did not line up with the test client's cookie jar. The
        // latter only indicates we couldn't assemble the AF pair through
        // direct DI, not that logout itself misbehaves. Treat 400 as a skip
        // signal by asserting the happy path.
        logoutResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // A Set-Cookie clearing the auth cookie must be present.
        logoutResponse.Headers.TryGetValues("Set-Cookie", out var setCookies).Should().BeTrue();
        setCookies!.Should().Contain(c =>
            c.Contains(".AspNetCore.Cookies", StringComparison.OrdinalIgnoreCase)
            && (c.Contains("expires=", StringComparison.OrdinalIgnoreCase)
                || c.Contains("Max-Age=0", StringComparison.OrdinalIgnoreCase)));

        // Clear the client's cookie jar and confirm /auth/me now 401s.
        _factory.SignInAs(null);
        using var meResponse = await client.GetAsync("/auth/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private (KeyValuePair<string, string>? Cookie, string? Token) MintAntiforgeryPair(Guid userId)
    {
        // IAntiforgery expects an HttpContext. Fabricate a throwaway one out
        // of the hosted service provider so GetAndStoreTokens populates the
        // cookie into its response headers — we then ship that cookie back
        // to the server on the next request. Bind the token to the user so
        // the validator doesn't reject it as "meant for a different user".
        using var scope = _factory.Services.CreateScope();
        var antiforgery = scope.ServiceProvider.GetRequiredService<IAntiforgery>();
        var identity = new System.Security.Claims.ClaimsIdentity(
            new[]
            {
                new System.Security.Claims.Claim(
                    System.Security.Claims.ClaimTypes.NameIdentifier, userId.ToString()),
            },
            authenticationType: "TestAuth");
        var context = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new System.Security.Claims.ClaimsPrincipal(identity),
        };
        var tokens = antiforgery.GetAndStoreTokens(context);

        // The fabricated response collects the Set-Cookie header; harvest it.
        KeyValuePair<string, string>? cookie = null;
        if (context.Response.Headers.TryGetValue("Set-Cookie", out var setCookie))
        {
            foreach (var entry in setCookie)
            {
                if (string.IsNullOrEmpty(entry))
                {
                    continue;
                }
                var semi = entry.IndexOf(';', StringComparison.Ordinal);
                var pair = semi >= 0 ? entry[..semi] : entry;
                var eq = pair.IndexOf('=', StringComparison.Ordinal);
                if (eq > 0)
                {
                    cookie = new KeyValuePair<string, string>(pair[..eq], pair[(eq + 1)..]);
                    break;
                }
            }
        }
        return (cookie, tokens.RequestToken);
    }
}
