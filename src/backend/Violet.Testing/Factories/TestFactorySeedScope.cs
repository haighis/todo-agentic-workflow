using System.Threading;

namespace Violet.Testing.Factories;

/// <summary>
/// Ambient seed for <see cref="Bogus.Faker"/>-based factories. Per ADR-009,
/// factory data must be reproducible — we derive the seed from the current
/// test's name so every assertion sees the same values on every run.
/// </summary>
/// <remarks>
/// <para>
/// Tests wrap their arrange block with
/// <c>using var _ = TestFactorySeedScope.For(nameof(MyTest));</c> to set the
/// seed. Outside any scope the factories fall back to <see cref="DefaultSeed"/>
/// so ad-hoc usage is still deterministic.
/// </para>
/// <para>
/// The seed is held in an <see cref="AsyncLocal{T}"/> so parallel xUnit tests
/// don't step on each other.
/// </para>
/// </remarks>
public sealed class TestFactorySeedScope : IDisposable
{
    /// <summary>Seed used when no scope is active. Arbitrary constant; stable across runs.</summary>
    public const int DefaultSeed = 0x56_10_1E_7F;

    private static readonly AsyncLocal<int?> s_current = new();

    private readonly int? _previous;

    private TestFactorySeedScope(int seed)
    {
        _previous = s_current.Value;
        s_current.Value = seed;
    }

    /// <summary>Current ambient seed (or the default if no scope is active).</summary>
    public static int CurrentSeed => s_current.Value ?? DefaultSeed;

    /// <summary>Derives a stable seed from a test name and activates it.</summary>
    public static TestFactorySeedScope For(string testName)
    {
        if (testName is null)
        {
            throw new ArgumentNullException(nameof(testName));
        }
        return new TestFactorySeedScope(HashTestName(testName));
    }

    /// <summary>Uses an explicit integer seed. Handy for regression repros.</summary>
    public static TestFactorySeedScope ForSeed(int seed) => new(seed);

    /// <summary>
    /// Stable, platform-independent hash of a test name. <see cref="string.GetHashCode()"/>
    /// is randomized per-process in .NET Core, so we roll our own FNV-1a.
    /// </summary>
    internal static int HashTestName(string testName)
    {
        unchecked
        {
            const int fnvOffset = unchecked((int)2166136261);
            const int fnvPrime = 16777619;
            int hash = fnvOffset;
            foreach (char ch in testName)
            {
                hash = (hash ^ ch) * fnvPrime;
            }
            return hash & 0x7FFFFFFF;
        }
    }

    public void Dispose()
    {
        s_current.Value = _previous;
    }
}
