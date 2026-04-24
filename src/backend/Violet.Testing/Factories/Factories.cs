using Bogus;
using Violet.Domain.Conversations;
using Violet.Domain.Enums;
using Violet.Domain.Goals;
using Violet.Domain.Notifications;
using Violet.Domain.Scheduling;
using Violet.Domain.Todos;
using Violet.Domain.Users;

namespace Violet.Testing.Factories;

/// <summary>
/// Bogus-backed builders for every aggregate root. Every factory goes through
/// the public domain constructor (never reflection), so invariants stay
/// enforced. Data is seeded from the ambient <see cref="TestFactorySeedScope"/>
/// — wrap the arrange block in <c>using var _ = TestFactorySeedScope.For(nameof(MyTest));</c>
/// for bit-identical reruns (ADR-009).
/// </summary>
public static class Factories
{
    /// <summary>
    /// Current ambient seed resolved at call time. Each factory constructs a
    /// fresh <see cref="Faker{T}"/> off this so consecutive calls within a
    /// <c>TestFactorySeedScope</c> all pull from the same seeded stream.
    /// </summary>
    private static int Seed => TestFactorySeedScope.CurrentSeed;

    /// <summary>Builds a <see cref="User"/> with deterministic profile + optional external identity.</summary>
    public static Faker<User> User()
    {
        return new Faker<User>()
            .UseSeed(Seed)
            .CustomInstantiator(f => Violet.Domain.Users.User.Create(
                displayName: f.Name.FullName(),
                email: f.Internet.Email(),
                ianaTimeZone: "Europe/London"));
    }

    /// <summary>Builds a <see cref="TodoList"/> owned by <paramref name="ownerId"/>.</summary>
    public static Faker<TodoList> TodoList(Guid ownerId)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Faker<TodoList>()
            .UseSeed(Seed)
            .CustomInstantiator(f => Violet.Domain.Todos.TodoList.Create(
                ownerId: ownerId,
                name: f.Commerce.Department(1),
                description: f.Lorem.Sentence(4),
                colorHex: f.Random.Bool(0.3f) ? f.Internet.Color().ToUpperInvariant() : null));
    }

    /// <summary>Builds a <see cref="TodoItem"/> owned by <paramref name="ownerId"/>.</summary>
    public static Faker<TodoItem> TodoItem(Guid ownerId, Guid? listId = null, Guid? goalId = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Faker<TodoItem>()
            .UseSeed(Seed)
            .CustomInstantiator(f => Violet.Domain.Todos.TodoItem.Create(
                ownerId: ownerId,
                title: f.Hacker.Phrase(),
                description: f.Lorem.Sentence(8),
                listId: listId,
                goalId: goalId,
                priority: f.PickRandom<Priority>(),
                dueDate: f.Date.FutureOffset(1).UtcDateTime,
                sortOrder: f.Random.Int(0, 100)));
    }

    /// <summary>Builds a <see cref="Goal"/> owned by <paramref name="ownerId"/>.</summary>
    public static Faker<Goal> Goal(Guid ownerId)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Faker<Goal>()
            .UseSeed(Seed)
            .CustomInstantiator(f => Violet.Domain.Goals.Goal.Create(
                ownerId: ownerId,
                title: f.Company.CatchPhrase(),
                description: f.Lorem.Sentence(6),
                targetDate: f.Date.FutureOffset(2).UtcDateTime));
    }

    /// <summary>Builds a <see cref="Conversation"/> owned by <paramref name="ownerId"/>, started at <paramref name="startedAtUtc"/> (defaults to <see cref="TestClock.DefaultNow"/>).</summary>
    public static Faker<Conversation> Conversation(Guid ownerId, DateTime? startedAtUtc = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        var start = startedAtUtc ?? TestClock.DefaultNow;
        return new Faker<Conversation>()
            .UseSeed(Seed)
            .CustomInstantiator(_ => Violet.Domain.Conversations.Conversation.Start(ownerId, start));
    }

    /// <summary>
    /// Builds a <see cref="Message"/> by appending it to <paramref name="conversation"/>.
    /// Messages cannot exist standalone — they are owned by a conversation.
    /// </summary>
    public static Faker<Message> Message(Conversation conversation, DateTime? createdAtUtc = null)
    {
        if (conversation is null)
        {
            throw new ArgumentNullException(nameof(conversation));
        }
        var created = createdAtUtc ?? TestClock.DefaultNow;
        return new Faker<Message>()
            .UseSeed(Seed)
            .CustomInstantiator(f => conversation.AppendMessage(
                role: f.PickRandom<MessageRole>(),
                content: f.Lorem.Paragraph(),
                createdAtUtc: created,
                tokensIn: f.Random.Int(0, 400),
                tokensOut: f.Random.Int(0, 400),
                toolCallsJson: null));
    }

    /// <summary>Builds an empty <see cref="NotificationPreference"/> for <paramref name="ownerId"/>.</summary>
    public static Faker<NotificationPreference> NotificationPreference(Guid ownerId)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Faker<NotificationPreference>()
            .UseSeed(Seed)
            .CustomInstantiator(_ => Violet.Domain.Notifications.NotificationPreference.Create(ownerId));
    }

    /// <summary>
    /// Builds a <see cref="ChannelBinding"/> by upserting it into
    /// <paramref name="preference"/> (bindings cannot exist outside an aggregate).
    /// </summary>
    public static Faker<ChannelBinding> ChannelBinding(NotificationPreference preference, Channel? channel = null)
    {
        if (preference is null)
        {
            throw new ArgumentNullException(nameof(preference));
        }
        return new Faker<ChannelBinding>()
            .UseSeed(Seed)
            .CustomInstantiator(f => preference.Upsert(
                channel: channel ?? f.PickRandom<Channel>(),
                isEnabled: f.Random.Bool(0.8f),
                address: f.Internet.Email(),
                quietHoursStartLocal: new TimeOnly(22, 0),
                quietHoursEndLocal: new TimeOnly(7, 0),
                dailyCap: f.Random.Int(1, 20)));
    }

    /// <summary>Builds a <see cref="ScheduledJob"/> owned by <paramref name="ownerId"/>.</summary>
    public static Faker<ScheduledJob> ScheduledJob(Guid ownerId, ScheduledJobType? jobType = null)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id is required.", nameof(ownerId));
        }
        return new Faker<ScheduledJob>()
            .UseSeed(Seed)
            .CustomInstantiator(f => Violet.Domain.Scheduling.ScheduledJob.Create(
                ownerId: ownerId,
                jobType: jobType ?? f.PickRandom<ScheduledJobType>(),
                scheduledForUtc: f.Date.FutureOffset(1).UtcDateTime,
                relatedEntityId: f.Random.Bool(0.5f) ? Guid.NewGuid() : null));
    }
}
