namespace Violet.Application.Notifications;

/// <summary>
/// Hand-rolled exponential-backoff retry over <see cref="IChannelDispatcher"/>.
/// Plan-002 T12.
/// </summary>
/// <remarks>
/// Pulls in <c>Polly</c> as a transitive dependency for future composition,
/// but Sprint 4 implements the loop explicitly so the contract (3 retries,
/// 200ms / 1s / 5s, give-up records a <c>FailedDispatch</c>) is unambiguous
/// and the unit tests don't have to mock Polly internals.
/// </remarks>
public static class NotificationRetryPolicy
{
    /// <summary>The fixed back-off schedule used between attempts.</summary>
    public static readonly IReadOnlyList<TimeSpan> Backoffs = new[]
    {
        TimeSpan.FromMilliseconds(200),
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(5),
    };

    /// <summary>
    /// Attempts the send, retrying transient failures up to
    /// <c>1 + Backoffs.Count</c> times. Each retry observes the provider's
    /// <see cref="DispatchResult.RetryAfterSeconds"/> when set, otherwise the
    /// <see cref="Backoffs"/> entry. Returns the final result; the caller is
    /// responsible for recording a <c>FailedDispatch</c> row when the result
    /// is unsuccessful.
    /// </summary>
    /// <param name="dispatcher">The channel dispatcher to invoke.</param>
    /// <param name="message">The outbound message.</param>
    /// <param name="onRetry">
    /// Optional hook invoked before each retry. Receives the attempt index
    /// (1-based) and the previous failure. Used by the dispatcher pipeline
    /// to bump the retry counter metric.
    /// </param>
    /// <param name="delay">
    /// Delay implementation. Defaults to <see cref="Task.Delay(TimeSpan, CancellationToken)"/>;
    /// tests inject a no-op so the retry loop is instantaneous.
    /// </param>
    public static async Task<RetryAttempt> ExecuteAsync(
        IChannelDispatcher dispatcher,
        OutboundMessage message,
        Action<int, DispatchResult>? onRetry = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        CancellationToken ct = default)
    {
        if (dispatcher is null) { throw new ArgumentNullException(nameof(dispatcher)); }
        if (message is null) { throw new ArgumentNullException(nameof(message)); }

        delay ??= Task.Delay;

        var attempts = 0;
        DispatchResult last = DispatchResult.Permanent("not_invoked", "Dispatcher was never invoked.");
        while (attempts < Backoffs.Count + 1)
        {
            attempts++;
            last = await dispatcher.SendAsync(message, ct).ConfigureAwait(false);
            if (last.Success || !last.IsTransient)
            {
                return new RetryAttempt(last, attempts);
            }
            if (attempts > Backoffs.Count)
            {
                break;
            }
            var hint = last.RetryAfterSeconds > 0
                ? TimeSpan.FromSeconds(last.RetryAfterSeconds)
                : Backoffs[attempts - 1];
            onRetry?.Invoke(attempts, last);
            await delay(hint, ct).ConfigureAwait(false);
        }
        return new RetryAttempt(last, attempts);
    }
}

/// <summary>Aggregate result of <see cref="NotificationRetryPolicy.ExecuteAsync"/>.</summary>
public sealed record RetryAttempt(DispatchResult Result, int Attempts);
