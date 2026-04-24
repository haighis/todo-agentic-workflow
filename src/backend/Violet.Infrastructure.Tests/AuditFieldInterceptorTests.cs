using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Violet.Domain.Todos;
using Violet.Domain.Users;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Verifies that <c>AuditFieldInterceptor</c> stamps <c>CreatedAt</c> /
/// <c>UpdatedAt</c> on insert and advances only <c>UpdatedAt</c> on update.
/// Also confirms the Id gets assigned when the aggregate reaches
/// <c>SaveChanges</c> with <c>Guid.Empty</c>.
/// </summary>
public class AuditFieldInterceptorTests : IClassFixture<DbContextFixture>
{
    private readonly DbContextFixture _fixture;

    public AuditFieldInterceptorTests(DbContextFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Insert_Stamps_CreatedAt_And_UpdatedAt_As_Utc()
    {
        var insertAt = new DateTime(2026, 4, 1, 9, 0, 0, DateTimeKind.Utc);
        _fixture.Clock.Set(insertAt);

        var user = User.Create("Alice", $"alice-{Guid.NewGuid():N}@example.com", "Europe/London");
        using (var ctx = _fixture.CreateContext())
        {
            ctx.Users.Add(user);
            await ctx.SaveChangesAsync();
        }

        user.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        user.UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
        user.CreatedAt.Should().Be(insertAt);
        user.UpdatedAt.Should().Be(insertAt);
        user.Id.Should().NotBe(Guid.Empty, "the interceptor assigns a UUIDv7 id when none is provided");
    }

    [Fact]
    public async Task Update_Advances_Only_UpdatedAt()
    {
        // Seed
        var insertAt = new DateTime(2026, 4, 1, 9, 0, 0, DateTimeKind.Utc);
        _fixture.Clock.Set(insertAt);

        var list = TodoList.Create(Guid.NewGuid(), "Inbox");
        using (var ctx = _fixture.CreateContext())
        {
            // Bypass global filter — we're asserting stamping, not tenancy here.
            _fixture.CurrentUser.UserId = list.OwnerId;
            ctx.TodoLists.Add(list);
            await ctx.SaveChangesAsync();
        }

        var createdAt = list.CreatedAt;
        var firstUpdatedAt = list.UpdatedAt;

        // Deterministically advance the test clock instead of sleeping.
        _fixture.Clock.Advance(TimeSpan.FromMinutes(5));
        var updateAt = _fixture.Clock.UtcNow;

        // Mutate
        using (var ctx = _fixture.CreateContext())
        {
            _fixture.CurrentUser.UserId = list.OwnerId;
            var loaded = await ctx.TodoLists.SingleAsync(l => l.Id == list.Id);
            loaded.Rename("Inbox (renamed)");
            await ctx.SaveChangesAsync();

            loaded.CreatedAt.Should().Be(createdAt, "CreatedAt must be immutable after insert");
            loaded.UpdatedAt.Should().Be(updateAt);
            loaded.UpdatedAt.Should().BeAfter(firstUpdatedAt);
            loaded.UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
        }
    }
}
