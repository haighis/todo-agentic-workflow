using FluentAssertions;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T14 — same inputs always derive the same key; different inputs
/// derive different keys; key ordering of <c>templateData</c> does not matter.
/// </summary>
public class NotificationIdempotencyKeyTests
{
    private static readonly Guid User = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTime At = new(2026, 4, 21, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Same_Inputs_Produce_Same_Key()
    {
        var data = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" };
        var k1 = NotificationIdempotencyKey.Compute(User, Channel.Email, "t", data, At);
        var k2 = NotificationIdempotencyKey.Compute(User, Channel.Email, "t", data, At);
        k1.Should().Be(k2);
        k1.Length.Should().Be(64);
    }

    [Fact]
    public void Reordered_TemplateData_Produces_Same_Key()
    {
        var d1 = new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" };
        var d2 = new Dictionary<string, string> { ["b"] = "2", ["a"] = "1" };
        NotificationIdempotencyKey.Compute(User, Channel.Email, "t", d1, At)
            .Should().Be(NotificationIdempotencyKey.Compute(User, Channel.Email, "t", d2, At));
    }

    [Fact]
    public void Different_Channel_Produces_Different_Key()
    {
        var data = new Dictionary<string, string>();
        NotificationIdempotencyKey.Compute(User, Channel.Email, "t", data, At)
            .Should().NotBe(NotificationIdempotencyKey.Compute(User, Channel.Sms, "t", data, At));
    }

    [Fact]
    public void Different_TemplateId_Produces_Different_Key()
    {
        var data = new Dictionary<string, string>();
        NotificationIdempotencyKey.Compute(User, Channel.Email, "a", data, At)
            .Should().NotBe(NotificationIdempotencyKey.Compute(User, Channel.Email, "b", data, At));
    }
}
