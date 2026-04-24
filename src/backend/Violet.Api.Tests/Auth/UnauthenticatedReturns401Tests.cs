using System.Net;
using FluentAssertions;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-006 T27: an unauthenticated request to an authorized endpoint returns
/// 401 and does not issue a session cookie. <c>/api/v1/todos</c> doesn't exist
/// yet (plan-007 adds it), so we target <c>/auth/me</c> which is already
/// gated by <c>RequireAuthorization</c>.
/// </summary>
public class UnauthenticatedReturns401Tests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public UnauthenticatedReturns401Tests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AuthMe_Unauthenticated_Returns401_NoCookieIssued()
    {
        _factory.SignInAs(null);
        using var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
        });

        using var response = await client.GetAsync("/auth/me");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.Contains("Set-Cookie").Should().BeFalse(
            "a plain 401 must not plant a session cookie");
    }
}
