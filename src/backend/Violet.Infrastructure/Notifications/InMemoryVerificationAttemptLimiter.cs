using System.Collections.Concurrent;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Process-local sliding-window limiter for the phone-verification confirm
/// endpoint. Plan-002 T28.
/// </summary>
/// <remarks>
/// <para>
/// Window: 15 minutes. Cap: 5 attempts per user + channel. Deliberately
/// coarse — the point is to prevent a brute-force iteration over the 6-digit
/// search space, not to be a precise throttle.
/// </para>
/// <para>
/// Storage is a <see cref="ConcurrentDictionary{TKey,TValue}"/> keyed on
/// <c>(userId, channel)</c> carrying a small circular buffer of timestamps.
/// Each <see cref="TryConsume"/> call drops entries older than the window
/// before recording the new one. Entries never escape the process — spinning
/// up a fresh host resets the counter, matching the Sprint-5 scope.
/// </para>
/// <para>
/// TODO(plan-002-later): swap for Redis or Azure-Cache-backed implementation
/// so multi-host deployments share the cap.
/// </para>
/// </remarks>
public sealed class InMemoryVerificationAttemptLimiter : IVerificationAttemptLimiter
{
    /// <summary>Sliding window in which attempts are counted.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    /// <summary>Maximum attempts per user + channel within <see cref="Window"/>.</summary>
    public const int MaxAttempts = 5;

    private readonly ConcurrentDictionary<(Guid UserId, Channel Channel), Queue<DateTime>> _attempts = new();

    public bool TryConsume(Guid userId, Channel channel, DateTime nowUtc)
    {
        var key = (userId, channel);
        var queue = _attempts.GetOrAdd(key, _ => new Queue<DateTime>());
        lock (queue)
        {
            var cutoff = nowUtc - Window;
            while (queue.Count > 0 && queue.Peek() < cutoff)
            {
                queue.Dequeue();
            }
            if (queue.Count >= MaxAttempts)
            {
                return false;
            }
            queue.Enqueue(nowUtc);
            return true;
        }
    }
}
