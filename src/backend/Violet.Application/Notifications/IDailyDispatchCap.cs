using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Tracks the number of notifications dispatched per user per channel inside
/// a UTC day. Plan-002 T10.
/// </summary>
/// <remarks>
/// Sprint 4 ships an in-memory implementation; multi-pod hosts must replace
/// this with a Redis (or DB-row) backed counter. The contract is intentionally
/// narrow so a future swap is a one-line DI change.
/// </remarks>
public interface IDailyDispatchCap
{
    /// <summary>
    /// Returns true if the user is still under <paramref name="cap"/> for
    /// <paramref name="channel"/> on the supplied UTC day; bumps the counter
    /// as a side-effect so the next caller sees the incremented value.
    /// A cap of <c>0</c> is treated as "no cap".
    /// </summary>
    bool TryConsume(Guid userId, Channel channel, int cap, DateTime utcDay);
}
