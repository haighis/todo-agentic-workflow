using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Violet.Domain.Todos;
using Violet.Domain.Users;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Proves the global query filter (ADR-005 §Multi-tenancy seam, ADR-006) hides
/// one user's rows from the other's ordinary <c>DbSet</c> queries, including
/// when joined via <c>TodoList</c>. Also asserts <c>IgnoreQueryFilters</c>
/// surfaces both, confirming that the filter is the only thing doing the hiding.
/// </summary>
public class GlobalQueryFilterTests : IClassFixture<DbContextFixture>
{
    private readonly DbContextFixture _fixture;

    public GlobalQueryFilterTests(DbContextFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Queries_Only_Return_Current_Users_Rows()
    {
        // Arrange: two users, each with their own list and two items.
        var alice = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "UTC");
        var bob = User.Create("Bob", $"bob-{Guid.NewGuid():N}@example.com", "UTC");

        using (var ctx = _fixture.CreateContext())
        {
            ctx.Users.AddRange(alice, bob);
            await ctx.SaveChangesAsync();
        }

        var aliceList = TodoList.Create(alice.Id, "Alice list");
        var bobList = TodoList.Create(bob.Id, "Bob list");

        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = alice.Id;
            ctx.TodoLists.Add(aliceList);
            ctx.TodoItems.Add(TodoItem.Create(alice.Id, "Alice A", listId: aliceList.Id));
            ctx.TodoItems.Add(TodoItem.Create(alice.Id, "Alice B", listId: aliceList.Id));
            await ctx.SaveChangesAsync();
        }

        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = bob.Id;
            ctx.TodoLists.Add(bobList);
            ctx.TodoItems.Add(TodoItem.Create(bob.Id, "Bob A", listId: bobList.Id));
            await ctx.SaveChangesAsync();
        }

        // Act + Assert: Alice sees only Alice's items, Bob sees only Bob's.
        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = alice.Id;
            var aliceItems = await ctx.TodoItems.ToListAsync();
            aliceItems.Should().HaveCount(2);
            aliceItems.Should().OnlyContain(i => i.OwnerId == alice.Id);

            // Join via TodoList — the filter applies transitively because both sides are user-scoped.
            var aliceJoined = await (
                from item in ctx.TodoItems
                join list in ctx.TodoLists on item.ListId equals list.Id
                select new { item.Id, list.Name }).ToListAsync();
            aliceJoined.Should().HaveCount(2);
            aliceJoined.Should().OnlyContain(x => x.Name == "Alice list");
        }

        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = bob.Id;
            var bobItems = await ctx.TodoItems.ToListAsync();
            bobItems.Should().HaveCount(1);
            bobItems.Single().OwnerId.Should().Be(bob.Id);
        }

        // IgnoreQueryFilters reveals everything — confirms the filter is the only gatekeeper.
        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = alice.Id;
            var all = await ctx.TodoItems.IgnoreQueryFilters().ToListAsync();
            all.Should().HaveCount(3);
            all.Select(i => i.OwnerId).Should().Contain(new[] { alice.Id, bob.Id });
        }

        // Null current user hides every row from ordinary queries.
        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = null;
            var none = await ctx.TodoItems.ToListAsync();
            none.Should().BeEmpty();
        }
    }
}
