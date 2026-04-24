using System.Linq;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Tests.Infrastructure;
using Violet.Application.Auth;
using Violet.Infrastructure.Persistence;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Sign-in flow invariants for Auth0 OIDC (provider key <c>auth0</c>).
/// Drives <see cref="IExternalIdentityResolver"/> directly per ADR-006 / plan-006.
/// </summary>
public class Auth0SignInFlowTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public Auth0SignInFlowTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task First_Login_Creates_User_And_ExternalIdentity()
    {
        _factory.SignInAs(null);
        using var scope = _factory.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IExternalIdentityResolver>();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();

        var descriptor = new ExternalIdentityDescriptor(
            Provider: "auth0",
            ProviderUserId: "auth0|user-1",
            Email: "newcomer@example.com",
            EmailVerified: true,
            DisplayName: "Newcomer",
            IanaTimeZone: "Europe/London");

        var user = await resolver.ResolveOrCreateAsync(descriptor);
        await db.SaveChangesAsync();

        user.Email.Should().Be("newcomer@example.com");
        user.ExternalIdentities.Should().HaveCount(1);
        user.ExternalIdentities.Single().Provider.Should().Be("auth0");

        var again = await resolver.ResolveOrCreateAsync(descriptor);
        await db.SaveChangesAsync();
        again.Id.Should().Be(user.Id);
        (await db.Users.IgnoreQueryFilters().CountAsync(u => u.Id == user.Id))
            .Should().Be(1);
    }

    [Fact]
    public async Task Second_Auth0_Subject_Same_Verified_Email_Links_Without_Duplicate_User()
    {
        _factory.SignInAs(null);
        using var scope = _factory.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IExternalIdentityResolver>();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();

        var email = $"linker-{Guid.NewGuid():N}@example.com";
        var first = new ExternalIdentityDescriptor(
            Provider: "auth0",
            ProviderUserId: "auth0|first-sub",
            Email: email,
            EmailVerified: true,
            DisplayName: "Linker",
            IanaTimeZone: "UTC");
        var firstUser = await resolver.ResolveOrCreateAsync(first);
        await db.SaveChangesAsync();

        var second = new ExternalIdentityDescriptor(
            Provider: "auth0",
            ProviderUserId: "auth0|second-sub",
            Email: email,
            EmailVerified: true,
            DisplayName: "Linker",
            IanaTimeZone: "UTC");
        var linkedUser = await resolver.ResolveOrCreateAsync(second);
        await db.SaveChangesAsync();

        linkedUser.Id.Should().Be(firstUser.Id, "same verified email links identities on the same User");
        linkedUser.ExternalIdentities.Select(e => e.ProviderUserId).OrderBy(s => s)
            .Should().Equal("auth0|first-sub", "auth0|second-sub");
    }

    [Fact]
    public async Task Repeat_Login_Refreshes_Email_At_Provider_But_Reuses_User()
    {
        _factory.SignInAs(null);
        using var scope = _factory.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IExternalIdentityResolver>();
        var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();

        var sub = $"auth0|{Guid.NewGuid():N}";
        var first = await resolver.ResolveOrCreateAsync(new ExternalIdentityDescriptor(
            "auth0", sub,
            Email: "old@example.com", EmailVerified: true,
            DisplayName: "Pat", IanaTimeZone: "UTC"));
        await db.SaveChangesAsync();

        var again = await resolver.ResolveOrCreateAsync(new ExternalIdentityDescriptor(
            "auth0", sub,
            Email: "new@example.com", EmailVerified: true,
            DisplayName: "Pat", IanaTimeZone: "UTC"));
        await db.SaveChangesAsync();

        again.Id.Should().Be(first.Id);
        var identity = again.ExternalIdentities.Single(e => e.Provider == "auth0");
        identity.EmailAtProvider.Should().Be("new@example.com",
            "resolver refreshes EmailAtProvider every login");
    }
}
