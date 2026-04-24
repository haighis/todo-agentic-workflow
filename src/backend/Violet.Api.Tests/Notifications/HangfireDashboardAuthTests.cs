using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Xunit;
using HangfireDashboardAuthFilter = Violet.Api.Hangfire.HangfireDashboardAuthFilter;

namespace Violet.Api.Tests.Notifications;

/// <summary>
/// Plan-002 T35 — exercises <see cref="HangfireDashboardAuthFilter.IsAuthorized"/>
/// which is the pure-logic core of the filter. The <c>Authorize</c>
/// overload is a thin adapter over this method; constructing a real
/// <see cref="Hangfire.Dashboard.DashboardContext"/> would require a
/// storage + route context that Hangfire versions under different internal
/// names across minor releases.
/// </summary>
public class HangfireDashboardAuthTests
{
    [Fact]
    public void Development_Environment_Allows_Unauthenticated_Request()
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        HangfireDashboardAuthFilter
            .IsAuthorized(new StubEnvironment(Environments.Development), http)
            .Should().BeTrue();
    }

    [Fact]
    public void Test_Environment_Allows_Unauthenticated_Request()
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        HangfireDashboardAuthFilter
            .IsAuthorized(new StubEnvironment("Test"), http)
            .Should().BeTrue();
    }

    [Fact]
    public void Production_Rejects_Unauthenticated_Request()
    {
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
        HangfireDashboardAuthFilter
            .IsAuthorized(new StubEnvironment(Environments.Production), http)
            .Should().BeFalse();
    }

    [Fact]
    public void Production_Rejects_Authenticated_User_Without_System_Claim()
    {
        var identity = new ClaimsIdentity(authenticationType: "cookies");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()));
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

        HangfireDashboardAuthFilter
            .IsAuthorized(new StubEnvironment(Environments.Production), http)
            .Should().BeFalse();
    }

    [Fact]
    public void Production_Accepts_Principal_With_System_Claim()
    {
        var identity = new ClaimsIdentity(authenticationType: "cookies");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()));
        identity.AddClaim(new Claim(HangfireDashboardAuthFilter.SystemClaimType, "true"));
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

        HangfireDashboardAuthFilter
            .IsAuthorized(new StubEnvironment(Environments.Production), http)
            .Should().BeTrue();
    }

    private sealed class StubEnvironment : IHostEnvironment
    {
        public StubEnvironment(string name) => EnvironmentName = name;
        public string EnvironmentName { get; set; }
        public string ApplicationName { get; set; } = "violet-api";
        public string ContentRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
