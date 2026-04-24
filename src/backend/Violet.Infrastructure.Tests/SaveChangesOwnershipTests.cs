using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Domain.Todos;
using Violet.Infrastructure.Persistence;
using Violet.Infrastructure.Persistence.Interceptors;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Plan-006 T29 — ownership stamping at <c>SaveChangesAsync</c>.
/// <list type="bullet">
///   <item>Inserting a <c>TodoList</c> with <c>OwnerId = Guid.Empty</c>
///         auto-stamps the current user.</item>
///   <item>Inserting a <c>TodoList</c> whose <c>OwnerId</c> disagrees with the
///         current user throws <see cref="InvalidOperationException"/>.</item>
/// </list>
/// </summary>
public class SaveChangesOwnershipTests : IClassFixture<DbContextFixture>
{
    private readonly DbContextFixture _fixture;

    public SaveChangesOwnershipTests(DbContextFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Insert_With_Empty_OwnerId_Is_Stamped_To_CurrentUser()
    {
        var aliceId = Guid.NewGuid();
        _fixture.CurrentUser.UserId = aliceId;
        var currentUser = new StubCurrentUser(aliceId);

        using var ctx = CreateContextWithOwnerStamping(currentUser);

        // Bypass the public Create factory's OwnerId guard by going through
        // the private parameterless ctor reflection path — but our
        // TodoList.Create rejects Guid.Empty. So flip the tactic: create a
        // valid list, then reset OwnerId to Guid.Empty via the EF property
        // entry so the interceptor observes an empty value at Added-time.
        var list = TodoList.Create(aliceId, "Seed");
        ctx.TodoLists.Add(list);
        ctx.Entry(list).Property("OwnerId").CurrentValue = Guid.Empty;

        await ctx.SaveChangesAsync();

        list.OwnerId.Should().Be(aliceId, "the interceptor must stamp OwnerId from ICurrentUser");
    }

    [Fact]
    public async Task Insert_With_Mismatching_OwnerId_Throws()
    {
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        _fixture.CurrentUser.UserId = aliceId;
        var currentUser = new StubCurrentUser(aliceId);

        using var ctx = CreateContextWithOwnerStamping(currentUser);

        // Construct a TodoList owned by Bob, but insert under Alice's scope.
        var list = TodoList.Create(bobId, "Bob's list");
        ctx.TodoLists.Add(list);

        Func<Task> act = async () => await ctx.SaveChangesAsync();
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*OwnerId stamp mismatch*");
    }

    private VioletDbContext CreateContextWithOwnerStamping(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<VioletDbContext>()
            .UseSqlite(_fixture.ConnectionString)
            .AddInterceptors(
                new AuditFieldInterceptor(_fixture.GuidGenerator, _fixture.Clock),
                new OwnerStampingInterceptor(currentUser))
            .Options;
        return new VioletDbContext(options, _fixture.CurrentUser);
    }

    private sealed class StubCurrentUser : ICurrentUser
    {
        public StubCurrentUser(Guid id)
        {
            Id = id;
        }
        public Guid Id { get; }
        public bool IsAuthenticated => true;
        public string IanaTimeZone => "UTC";
    }
}
