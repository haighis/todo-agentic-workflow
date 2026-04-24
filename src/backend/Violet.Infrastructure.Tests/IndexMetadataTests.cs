using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Violet.Domain.Conversations;
using Violet.Domain.Goals;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Domain.Todos;
using Violet.Domain.Users;
using Xunit;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Pins the index set documented in ADR-005 §Indexes against the live
/// <c>IModel</c>. A dropped or altered index fails this test, so silent
/// schema drift cannot land.
/// </summary>
public class IndexMetadataTests : IClassFixture<DbContextFixture>
{
    private readonly DbContextFixture _fixture;

    public IndexMetadataTests(DbContextFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void User_Has_Unique_Email_Index()
        => AssertIndex<User>(unique: true, "Email");

    [Fact]
    public void ExternalIdentity_Has_Unique_Provider_ProviderUserId_Index()
    {
        using var ctx = _fixture.CreateContext();
        var entity = ctx.Model.FindEntityType(typeof(User))!
            .GetNavigations()
            .Single(n => n.Name == nameof(User.ExternalIdentities))
            .TargetEntityType;

        entity.GetIndexes().Should().Contain(i =>
            i.IsUnique &&
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "Provider", "ProviderUserId" }));
    }

    [Fact]
    public void TodoList_Has_OwnerId_Index()
        => AssertIndex<TodoList>(unique: false, "OwnerId");

    [Fact]
    public void TodoItem_Has_OwnerId_ListId_Index()
        => AssertIndex<TodoItem>(unique: false, "OwnerId", "ListId");

    [Fact]
    public void TodoItem_Has_OwnerId_IsCompleted_DueDate_Index()
        => AssertIndex<TodoItem>(unique: false, "OwnerId", "IsCompleted", "DueDate");

    [Fact]
    public void TodoItem_Has_OwnerId_GoalId_Index()
        => AssertIndex<TodoItem>(unique: false, "OwnerId", "GoalId");

    [Fact]
    public void Goal_Has_OwnerId_Status_Index()
        => AssertIndex<Goal>(unique: false, "OwnerId", "Status");

    [Fact]
    public void Conversation_Has_OwnerId_LastMessageAt_Desc_Index()
    {
        using var ctx = _fixture.CreateContext();
        // IsDescending is only materialized on the design-time model; the runtime
        // model throws when it is read. Query the design-time model explicitly.
        var designTimeModel = ctx.GetService<IDesignTimeModel>().Model;
        var entityType = designTimeModel.FindEntityType(typeof(Conversation))!;
        var index = entityType.GetIndexes().FirstOrDefault(i =>
            i.Properties.Select(p => p.Name).SequenceEqual(new[] { "OwnerId", "LastMessageAt" }));

        index.Should().NotBeNull();
        // IsDescending is null for all-ascending. For a mixed asc/desc index it returns a bool per column.
        index!.IsDescending.Should().NotBeNull("Conversation index must declare descending order on LastMessageAt");
        index.IsDescending!.Should().Equal(new[] { false, true });
    }

    [Fact]
    public void Message_Has_ConversationId_CreatedAt_Index()
        => AssertIndex<Message>(unique: false, "ConversationId", "CreatedAt");

    [Fact]
    public void NotificationPreference_Has_Unique_OwnerId_Index()
        => AssertIndex<NotificationPreference>(unique: true, "OwnerId");

    [Fact]
    public void ChannelBinding_Has_Unique_NotificationPreferenceId_Channel_Index()
        => AssertIndex<ChannelBinding>(unique: true, "NotificationPreferenceId", "Channel");

    [Fact]
    public void ScheduledJob_Has_OwnerId_ScheduledFor_Index()
        => AssertIndex<ScheduledJob>(unique: false, "OwnerId", "ScheduledFor");

    [Fact]
    public void ScheduledJob_Has_Status_ScheduledFor_Index()
        => AssertIndex<ScheduledJob>(unique: false, "Status", "ScheduledFor");

    private void AssertIndex<T>(bool unique, params string[] columns)
    {
        using var ctx = _fixture.CreateContext();
        var index = FindIndex<T>(ctx, columns);
        index.Should().NotBeNull(
            $"ADR-005 requires an index on {typeof(T).Name} ({string.Join(", ", columns)})");
        index!.IsUnique.Should().Be(unique);
    }

    private static IIndex? FindIndex<T>(DbContext ctx, params string[] columns)
    {
        var entityType = ctx.Model.FindEntityType(typeof(T))
            ?? throw new InvalidOperationException($"Entity {typeof(T).Name} not mapped.");

        return entityType.GetIndexes().FirstOrDefault(i =>
            i.Properties.Select(p => p.Name).SequenceEqual(columns));
    }
}
