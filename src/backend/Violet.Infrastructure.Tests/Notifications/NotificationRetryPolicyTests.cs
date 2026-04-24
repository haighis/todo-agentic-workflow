using FluentAssertions;
using Violet.Application.Notifications;
using Violet.Domain.Enums;
using Violet.Testing;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T13 — exercises <see cref="NotificationRetryPolicy"/> against
/// scripted dispatch outcomes: 429-then-200, 3x5xx-then-200, hard 4xx fail.
/// </summary>
public class NotificationRetryPolicyTests
{
    private static readonly OutboundMessage SampleMessage = new(
        UserId: Guid.NewGuid(),
        Address: "alice@example.com",
        Subject: "S", Body: "B", TemplateId: "t",
        TemplateData: new Dictionary<string, string>(),
        IdempotencyKey: "key");

    [Fact]
    public async Task Returns_Success_Without_Retry_On_First_Attempt()
    {
        var dispatcher = new ScriptedDispatcher(DispatchResult.Ok("ok-1"));
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage, delay: NoDelay);
        attempt.Result.Success.Should().BeTrue();
        attempt.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task Stops_Immediately_On_Permanent_Failure()
    {
        var dispatcher = new ScriptedDispatcher(
            DispatchResult.Permanent("400", "bad request"));
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage, delay: NoDelay);
        attempt.Result.Success.Should().BeFalse();
        attempt.Result.IsTransient.Should().BeFalse();
        attempt.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task Recovers_After_429_Then_200()
    {
        var dispatcher = new ScriptedDispatcher(
            DispatchResult.Transient("429", "rate-limited", retryAfterSeconds: 0),
            DispatchResult.Ok("ok-2"));
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage, delay: NoDelay);
        attempt.Result.Success.Should().BeTrue();
        attempt.Attempts.Should().Be(2);
    }

    [Fact]
    public async Task Recovers_After_Three_5xx_Then_200()
    {
        var dispatcher = new ScriptedDispatcher(
            DispatchResult.Transient("500", "boom"),
            DispatchResult.Transient("500", "boom"),
            DispatchResult.Transient("503", "still"),
            DispatchResult.Ok("ok-4"));
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage, delay: NoDelay);
        attempt.Result.Success.Should().BeTrue();
        attempt.Attempts.Should().Be(4);
    }

    [Fact]
    public async Task Gives_Up_After_Four_Transient_Failures()
    {
        var dispatcher = new ScriptedDispatcher(
            DispatchResult.Transient("500", "boom"),
            DispatchResult.Transient("500", "boom"),
            DispatchResult.Transient("500", "boom"),
            DispatchResult.Transient("500", "boom"));
        var attempt = await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage, delay: NoDelay);
        attempt.Result.Success.Should().BeFalse();
        attempt.Result.IsTransient.Should().BeTrue();
        attempt.Attempts.Should().Be(4);
    }

    [Fact]
    public async Task Honours_Provider_RetryAfter_Hint()
    {
        var observed = new List<TimeSpan>();
        var dispatcher = new ScriptedDispatcher(
            DispatchResult.Transient("429", "rate-limited", retryAfterSeconds: 7),
            DispatchResult.Ok("ok"));
        await NotificationRetryPolicy.ExecuteAsync(
            dispatcher, SampleMessage,
            delay: (ts, _) => { observed.Add(ts); return Task.CompletedTask; });
        observed.Should().ContainSingle().Which.Should().Be(TimeSpan.FromSeconds(7));
    }

    private static Task NoDelay(TimeSpan _, CancellationToken __) => Task.CompletedTask;

    private sealed class ScriptedDispatcher : IChannelDispatcher
    {
        private readonly Queue<DispatchResult> _results;
        public ScriptedDispatcher(params DispatchResult[] results)
        {
            _results = new Queue<DispatchResult>(results);
        }

        public Channel Channel => Channel.None;

        public Task<DispatchResult> SendAsync(OutboundMessage message, CancellationToken ct)
            => Task.FromResult(_results.Count > 0 ? _results.Dequeue() : DispatchResult.Ok("trailing-success"));
    }
}
