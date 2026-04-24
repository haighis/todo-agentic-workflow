using Violet.Domain.Abstractions;

namespace Violet.Testing;

/// <summary>
/// Test double for <see cref="IClock"/>. Tests control the ambient "now"
/// directly via <see cref="Set"/> / <see cref="Advance"/> and assert exact
/// audit timestamps instead of chasing wall-clock windows.
/// </summary>
/// <remarks>
/// Defaults to <c>2026-01-01T09:00:00Z</c> so every audit timestamp in the
/// default test arrangement is predictable. Thread-safe across reads/writes
/// via a simple lock; time is mutated by tests, not by production code.
/// </remarks>
public sealed class TestClock : IClock
{
    /// <summary>Default starting instant — arbitrary, stable, well-formed UTC.</summary>
    public static readonly DateTime DefaultNow = new(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);

    private readonly object _gate = new();
    private DateTime _utcNow;

    /// <summary>Creates a clock anchored at <see cref="DefaultNow"/>.</summary>
    public TestClock()
    {
        _utcNow = DefaultNow;
    }

    /// <summary>Creates a clock anchored at the supplied instant (must be UTC).</summary>
    public TestClock(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("TestClock must be initialized with a UTC DateTime.", nameof(utcNow));
        }
        _utcNow = utcNow;
    }

    /// <inheritdoc />
    public DateTime UtcNow
    {
        get
        {
            lock (_gate)
            {
                return _utcNow;
            }
        }
    }

    /// <summary>Pins the clock to a specific UTC instant.</summary>
    public void Set(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("TestClock must be set to a UTC DateTime.", nameof(utcNow));
        }
        lock (_gate)
        {
            _utcNow = utcNow;
        }
    }

    /// <summary>Moves the clock forward by <paramref name="delta"/>. Negative values are allowed for rewinds.</summary>
    public void Advance(TimeSpan delta)
    {
        lock (_gate)
        {
            _utcNow = _utcNow.Add(delta);
        }
    }
}
