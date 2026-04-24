using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Auth;
using Violet.Api.Tests.Infrastructure;
using Violet.Domain.Todos;
using Violet.Domain.Users;
using Violet.Infrastructure.Persistence;
using Violet.Testing;
using Xunit;

namespace Violet.Api.Tests.Auth;

/// <summary>
/// Plan-006 T28: cross-user isolation. Seeds two users via
/// <see cref="TwoUserFixture"/>; User A creates a TodoList; User B sees an
/// empty list through the ordinary query filter and fails the
/// <see cref="OwnerAuthorizationHandler"/> when simulating a resource lookup.
/// Runs in-process because HTTP endpoints for the aggregate don't exist yet
/// (plan-007).
/// </summary>
public class CrossUserIsolationTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public CrossUserIsolationTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task UserB_Cannot_See_Or_Own_UserA_List()
    {
        var fixture = new TwoUserFixture();
        var alice = fixture.Alice;
        var bob = fixture.Bob;

        // ---- Seed two Users outside the ownership interceptor.
        // Users aren't IOwnedByUser so the interceptor leaves them alone.
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(null);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Users.AddRange(alice, bob);
            await db.SaveChangesAsync();
        }

        // ---- As User A, create a TodoList.
        TodoList aliceList;
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(alice.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            aliceList = TodoList.Create(alice.Id, "Alice list");
            db.TodoLists.Add(aliceList);
            await db.SaveChangesAsync();
        }

        // ---- As User B, querying Lists through the filter sees nothing.
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(bob.Id);
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            var bobLists = await db.TodoLists.ToListAsync();
            bobLists.Should().BeEmpty(
                "User B must not see User A's lists even in read-all scenarios");
        }

        // ---- As User B, the OwnerLookup refuses authorization.
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(bob.Id);
            var lookup = scope.ServiceProvider.GetRequiredService<OwnerLookup>();
            var isOwner = await lookup.IsOwnerAsync(typeof(TodoList), aliceList.Id);
            isOwner.Should().BeFalse();
        }

        // ---- As User A, the same lookup succeeds.
        using (var scope = _factory.Services.CreateScope())
        {
            _factory.SignInAs(alice.Id);
            var lookup = scope.ServiceProvider.GetRequiredService<OwnerLookup>();
            var isOwner = await lookup.IsOwnerAsync(typeof(TodoList), aliceList.Id);
            isOwner.Should().BeTrue();
        }
    }
}
