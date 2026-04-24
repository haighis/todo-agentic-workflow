using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Violet.Api.Auth;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Xunit;

namespace Violet.Infrastructure.Tests.Auth;

/// <summary>
/// Unit tests for <see cref="CurrentUserAccessor"/>. Exercises all three
/// tiers of the ADR-006 lookup (HTTP claims, AsyncLocal impersonation,
/// neither) via both <see cref="ICurrentUser"/> and
/// <see cref="ICurrentUserAccessor"/> surfaces on a single instance.
/// </summary>
public sealed class CurrentUserAccessorTests
{
    private static readonly Guid UserId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ImpersonatedId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void AuthenticatedClaimPath_ReturnsIdAndTimeZone()
    {
        var (accessor, _) = BuildAccessor(
            claims: new Claim(ClaimTypes.NameIdentifier, UserId.ToString()),
            extraClaims: new Claim(CurrentUserAccessor.IanaTimeZoneClaimType, "Europe/London"));

        ICurrentUser currentUser = accessor;
        currentUser.IsAuthenticated.Should().BeTrue();
        currentUser.Id.Should().Be(UserId);
        currentUser.IanaTimeZone.Should().Be("Europe/London");

        ICurrentUserAccessor rowFilter = accessor;
        rowFilter.UserId.Should().Be(UserId);
    }

    [Fact]
    public void MissingClaimAndNoImpersonation_ICurrentUserId_Throws()
    {
        var (accessor, _) = BuildAccessor(claims: null);

        ICurrentUser currentUser = accessor;
        currentUser.IsAuthenticated.Should().BeFalse();

        Action act = () => _ = currentUser.Id;
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MissingClaimAndNoImpersonation_ICurrentUserAccessorUserId_IsNull()
    {
        var (accessor, _) = BuildAccessor(claims: null);

        ICurrentUserAccessor rowFilter = accessor;
        rowFilter.UserId.Should().BeNull();
    }

    [Fact]
    public void Impersonate_OverridesMissingClaim_AndUnwindsOnDispose()
    {
        var (accessor, scope) = BuildAccessor(claims: null);

        ICurrentUser currentUser = accessor;
        ICurrentUserAccessor rowFilter = accessor;

        using (scope.Impersonate(ImpersonatedId))
        {
            currentUser.IsAuthenticated.Should().BeTrue();
            currentUser.Id.Should().Be(ImpersonatedId);
            rowFilter.UserId.Should().Be(ImpersonatedId);
        }

        currentUser.IsAuthenticated.Should().BeFalse();
        rowFilter.UserId.Should().BeNull();
    }

    [Fact]
    public void IsAuthenticated_TracksClaimPresence()
    {
        var (accessorWithClaim, _) = BuildAccessor(claims: new Claim(ClaimTypes.NameIdentifier, UserId.ToString()));
        ((ICurrentUser)accessorWithClaim).IsAuthenticated.Should().BeTrue();

        var (accessorWithoutClaim, _) = BuildAccessor(claims: null);
        ((ICurrentUser)accessorWithoutClaim).IsAuthenticated.Should().BeFalse();
    }

    [Fact]
    public void HttpClaim_WinsOverImpersonation()
    {
        var (accessor, scope) = BuildAccessor(
            claims: new Claim(ClaimTypes.NameIdentifier, UserId.ToString()));

        using (scope.Impersonate(ImpersonatedId))
        {
            ((ICurrentUser)accessor).Id.Should().Be(UserId);
        }
    }

    [Fact]
    public void Impersonate_GuidEmpty_Throws()
    {
        var (_, scope) = BuildAccessor(claims: null);
        Action act = () => scope.Impersonate(Guid.Empty);
        act.Should().Throw<ArgumentException>();
    }

    private static (CurrentUserAccessor Accessor, UserImpersonationScope Scope) BuildAccessor(
        Claim? claims,
        Claim? extraClaims = null)
    {
        var httpContextAccessor = new HttpContextAccessor();
        if (claims is not null || extraClaims is not null)
        {
            var identity = new ClaimsIdentity("test");
            if (claims is not null)
            {
                identity.AddClaim(claims);
            }
            if (extraClaims is not null)
            {
                identity.AddClaim(extraClaims);
            }
            var ctx = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity),
            };
            httpContextAccessor.HttpContext = ctx;
        }
        else
        {
            httpContextAccessor.HttpContext = null;
        }

        var scope = new UserImpersonationScope();
        var accessor = new CurrentUserAccessor(httpContextAccessor, scope);
        return (accessor, scope);
    }
}
