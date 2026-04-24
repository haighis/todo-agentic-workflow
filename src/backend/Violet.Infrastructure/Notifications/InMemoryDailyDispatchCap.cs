using System.Collections.Concurrent;
using Violet.Application.Notifications;
using Violet.Domain.Enums;

namespace Violet.Infrastructure.Notifications;

/// <summary>
/// Single-pod in-memory <see cref="IDailyDispatchCap"/>. Plan-002 T10.
/// </summary>
/// <remarks>
/// TODO(plan-002 Phase 4): replace with a Redis-backed implementation so
/// multi-pod hosts share the counter. Until then the counter resets on
/// process restart — acceptable for Sprint 4 because reminder volume is low
/// and a restart-induced over-send is bounded by the per-channel cap.
/// </remarks>
public sealed class InMemoryDailyDispatchCap : IDailyDispatchCap
{
    private readonly ConcurrentDictionary<string, int> _counters = new(StringComparer.Ordinal);

    public bool TryConsume(Guid userId, Channel channel, int cap, DateTime utcDay)
    {
        if (cap <= 0)
        {
            return true;
        }
        var key = $"{userId:N}|{(int)channel}|{utcDay.Date:yyyyMMdd}";
        var newValue = _counters.AddOrUpdate(key, 1, (_, current) => current + 1);
        if (newValue > cap)
        {
            // Roll back the increment so subsequent callers don't see a
            // perpetually-over-cap counter.
            _counters.AddOrUpdate(key, 0, (_, current) => Math.Max(0, current - 1));
            return false;
        }
        return true;
    }
}
