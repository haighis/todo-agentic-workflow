using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Violet.Domain.Enums;
using Violet.Infrastructure.Notifications;
using Violet.Testing;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>Plan-002 T31 — signed unsubscribe token round-trip.</summary>
public class UnsubscribeTokenTests
{
    [Fact]
    public void Roundtrip_Returns_Original_User_And_Channel()
    {
        var clock = new TestClock();
        var factory = new UnsubscribeTokenFactory(new EphemeralDataProtectionProvider(), clock);
        var userId = Guid.NewGuid();

        var token = factory.Issue(userId, Channel.Email);

        factory.TryValidate(token, out var validatedUser, out var channel).Should().BeTrue();
        validatedUser.Should().Be(userId);
        channel.Should().Be(Channel.Email);
    }

    [Fact]
    public void Expired_Token_Is_Rejected()
    {
        var clock = new TestClock();
        var factory = new UnsubscribeTokenFactory(new EphemeralDataProtectionProvider(), clock);
        var userId = Guid.NewGuid();

        var token = factory.Issue(userId, Channel.Sms, TimeSpan.FromMinutes(5));
        clock.Advance(TimeSpan.FromMinutes(10));

        factory.TryValidate(token, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void Tampered_Token_Is_Rejected()
    {
        var clock = new TestClock();
        var factory = new UnsubscribeTokenFactory(new EphemeralDataProtectionProvider(), clock);
        var userId = Guid.NewGuid();
        var token = factory.Issue(userId, Channel.Sms);

        // Flip the last character to guarantee the data-protector envelope
        // no longer validates. Both candidate characters are valid base64/URL
        // symbols so the format check won't early-out before the MAC.
        var tampered = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');

        factory.TryValidate(tampered, out _, out _).Should().BeFalse();
    }

    [Fact]
    public void Tokens_Issued_By_Different_Provider_Are_Rejected()
    {
        var clock = new TestClock();
        var factoryA = new UnsubscribeTokenFactory(new EphemeralDataProtectionProvider(), clock);
        var factoryB = new UnsubscribeTokenFactory(new EphemeralDataProtectionProvider(), clock);
        var token = factoryA.Issue(Guid.NewGuid(), Channel.Email);

        factoryB.TryValidate(token, out _, out _).Should().BeFalse();
    }
}
