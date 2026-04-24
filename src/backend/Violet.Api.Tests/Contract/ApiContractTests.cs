using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.OpenApi;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Contract;

/// <summary>
/// Locks the ADR-007 contract invariants. Plan-007 T33.
/// </summary>
public class ApiContractTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public ApiContractTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Random_ApiV1_Resource_Returns_ProblemJson_With_TraceId()
    {
        var user = await _factory.SeedUserAsync();
        using var client = _factory.CreateClient();
        await client.SignInAsync(user.Id);

        // Probe every known singular GET-by-id route. Each must 404 for a
        // random GUID and respond in ProblemDetails shape with traceId.
        var probes = new[]
        {
            $"/api/v1/lists/{Guid.NewGuid()}",
            $"/api/v1/todos/{Guid.NewGuid()}",
            $"/api/v1/goals/{Guid.NewGuid()}",
            $"/api/v1/conversations/{Guid.NewGuid()}",
        };

        foreach (var probe in probes)
        {
            using var response = await client.GetAsync(probe);
            response.StatusCode.Should().Be(HttpStatusCode.NotFound, probe);
            response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json", probe);

            var body = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            body.Should().NotBeNull(probe);
            body!.Status.Should().Be(StatusCodes.Status404NotFound);
            body.Extensions.Should().ContainKey("traceId");
        }
    }

    [Fact]
    public void Every_ApiV1_Endpoint_Declares_Success_And_Problem_Metadata()
    {
        using var scope = _factory.Services.CreateScope();
        var sources = scope.ServiceProvider.GetRequiredService<EndpointDataSource>();
        var v1Routes = sources.Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => (e.RoutePattern.RawText ?? string.Empty)
                .StartsWith("api/v1/", StringComparison.OrdinalIgnoreCase)
                || (e.RoutePattern.RawText ?? string.Empty)
                    .StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase))
            .ToList();
        v1Routes.Should().NotBeEmpty("Phase 4–6 registers multiple /api/v1 endpoints");

        var offenders = new List<string>();
        foreach (var ep in v1Routes)
        {
            var responseTypes = ep.Metadata
                .OfType<Microsoft.AspNetCore.Http.Metadata.IProducesResponseTypeMetadata>()
                .ToList();
            if (responseTypes.Count == 0)
            {
                offenders.Add($"{ep.DisplayName}: no response metadata");
                continue;
            }
            var hasSuccess = responseTypes.Any(r => r.StatusCode is >= 200 and < 300);
            var hasProblem = responseTypes.Any(r => r.StatusCode is >= 400 and < 600);
            if (!hasSuccess)
            {
                offenders.Add($"{ep.DisplayName}: missing success Produces<T>");
            }
            if (!hasProblem)
            {
                offenders.Add($"{ep.DisplayName}: missing ProducesProblem");
            }
        }
        offenders.Should().BeEmpty();
    }

    [Fact]
    public void PagedResult_Schema_Exposes_NextCursor()
    {
        var props = typeof(PagedResult<object>).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.Name)
            .ToList();
        props.Should().Contain("NextCursor",
            "the paginated envelope reserves a cursor field for the future cursor-pagination migration");
    }
}
