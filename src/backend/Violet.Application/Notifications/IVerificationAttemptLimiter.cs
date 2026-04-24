using Violet.Domain.Enums;

namespace Violet.Application.Notifications;

/// <summary>
/// Per-user / per-channel confirm-attempt counter with a sliding time window.
/// Plan-002 T28 — gates the <c>/verify/confirm</c> endpoint so a single user
/// cannot exhaust the 6-digit search space on a captured address.
/// </summary>
/// <remarks>
/// <para>
/// The verification flow has two independent limiters:
/// <list type="number">
///   <item>This one — 5 confirm attempts per user/channel in a 15-min
///         sliding window. Blocks brute-force guessing of the plaintext
///         code without relying on the persisted attempt counter on the
///         <see cref="Violet.Domain.Notifications.VerificationCode"/> row
///         (which is refreshed every "start" call).</item>
///   <item>The ambient API rate limiter — 100 req/min shared across every
///         authenticated endpoint.</item>
/// </list>
/// </para>
/// <para>
/// Sprint 5 ships an in-memory implementation; TODO(plan-002-later) swap for
/// a Redis-backed store so horizontally scaled API hosts share the counter.
/// </para>
/// </remarks>
public interface IVerificationAttemptLimiter
{
    /// <summary>
    /// Records an attempt and returns true when the cap is still intact.
    /// False means the caller should be rejected without looking at the
    /// supplied code at all.
    /// </summary>
    bool TryConsume(Guid userId, Channel channel, DateTime nowUtc);
}
