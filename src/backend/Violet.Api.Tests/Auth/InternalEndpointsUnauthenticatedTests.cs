using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Violet.Api.Auth;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-007 T29e — the <c>/internal/*</c> surface (Phase 5.5) must reject
/// every call that doesn't present a valid <c>AgentService</c> bearer. This
/// fixture sweeps the four endpoints and asserts 401 on missing and invalid
/// bearer tokens, plus 401 on a missing acting-user header.
/// </summary>
public class InternalEndpointsUnauthenticatedTests : IClassFixture<VioletWebAppFactory>
{
    private const string ValidBearer = "test-token-must-be-at-least-32-chars-long!!";
    private const string ActingUser = "00000000-0000-0000-0000-000000000001";

    private readonly VioletWebAppFactory _factory;

    public InternalEndpointsUnauthenticatedTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    public static IEnumerable<object[]> InternalEndpoints => new[]
    {
        new object[] { HttpMethod.Post, "/internal/messages", (object)new { conversationId = Guid.NewGuid() } },
        new object[] { HttpMethod.Get, $"/internal/conversations/{Guid.NewGuid()}/context", (object?)null! },
        new object[] { HttpMethod.Post, "/internal/score-nudges", (object)new { scores = Array.Empty<object>() } },
        new object[] { HttpMethod.Post, "/internal/weekly-review", (object)new { summary = "noop" } },
    };

    [Theory]
    [MemberData(nameof(InternalEndpoints))]
    public async Task Missing_Bearer_Returns_401(HttpMethod method, string path, object? body)
    {
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();

        using var request = Build(method, path, body);
        // No Authorization header — should 401.
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, ActingUser);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(InternalEndpoints))]
    public async Task Invalid_Bearer_Returns_401(HttpMethod method, string path, object? body)
    {
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();

        using var request = Build(method, path, body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-the-real-token");
        request.Headers.Add(AgentServiceAuthenticationHandler.ActingUserHeader, ActingUser);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(InternalEndpoints))]
    public async Task Missing_ActingUser_Header_Returns_401(HttpMethod method, string path, object? body)
    {
        _factory.SignInAs(null);
        using var client = _factory.CreateClient();

        using var request = Build(method, path, body);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ValidBearer);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static HttpRequestMessage Build(HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null && method != HttpMethod.Get)
        {
            request.Content = JsonContent.Create(body);
        }
        return request;
    }
}
