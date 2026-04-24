using Violet.Domain.Common;
using Violet.Domain.Users;
using Violet.Testing.Factories;

namespace Violet.Testing;

/// <summary>
/// Precomposed fixture exposing two independent <see cref="User"/> aggregates
/// — "Alice" and "Bob" — for cross-tenant isolation tests. The fixture does
/// not touch the database: it just hands back two <see cref="User"/> instances
/// built through <see cref="Factories"/>, so tests can persist them (or keep
/// them in-memory) however they like.
/// </summary>
/// <remarks>
/// Replaces per-plan one-off two-user fixtures drafted in plans 005/006/007
/// (ADR-009 / plan-009 T9).
/// </remarks>
public sealed class TwoUserFixture
{
    /// <summary>Stable seed for Alice — derived from the fixture name so tests get the same profile every run.</summary>
    public const int AliceSeed = unchecked((int)0xA11CE_000);

    /// <summary>Stable seed for Bob — derived from the fixture name so tests get the same profile every run.</summary>
    public const int BobSeed = unchecked((int)0xB0B_000);

    public TwoUserFixture()
    {
        using (TestFactorySeedScope.ForSeed(AliceSeed))
        {
            Alice = Factories.Factories.User().Generate();
        }
        using (TestFactorySeedScope.ForSeed(BobSeed))
        {
            Bob = Factories.Factories.User().Generate();
        }
    }

    /// <summary>The first tenant. Distinct identity even though <see cref="Entity.Id"/> is only stamped on persist.</summary>
    public User Alice { get; }

    /// <summary>The second tenant. Produced from a different seed than <see cref="Alice"/>.</summary>
    public User Bob { get; }
}
