using System.Globalization;
using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Violet.Api.Endpoints.Filters;
using Xunit;

namespace Violet.Api.Tests.Endpoints;

/// <summary>
/// Plan-007 T14 — no live v1 endpoint is deprecated yet, but one test locks
/// the filter's behaviour: attaching it to a throwaway probe endpoint must
/// set <c>Deprecation: true</c> and a well-formed RFC-1123 <c>Sunset</c>
/// header on the response. Catches regressions before a real deprecation
/// ships.
/// </summary>
public class DeprecationHeadersFilterTests
{
    [Fact]
    public async Task Probe_Endpoint_Emits_Deprecation_And_Sunset_Headers()
    {
        var sunset = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
        const string reason = "replaced by v2";

        using var host = await new HostBuilder()
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();
                webHost.ConfigureServices(services =>
                {
                    services.AddRouting();
                });
                webHost.Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapGet("/deprecated-probe", () => Results.Ok("ok"))
                            .AddEndpointFilter(new DeprecationHeadersFilter(sunset, reason));
                    });
                });
            })
            .StartAsync();

        using var client = host.GetTestClient();
        using var response = await client.GetAsync("/deprecated-probe");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("Deprecation").Should().ContainSingle().Which.Should().Be("true");
        response.Headers.GetValues("Sunset").Should()
            .ContainSingle().Which.Should().Be(sunset.ToString("r", CultureInfo.InvariantCulture));
        response.Headers.GetValues("Deprecation-Reason").Should().ContainSingle().Which.Should().Be(reason);
    }
}
