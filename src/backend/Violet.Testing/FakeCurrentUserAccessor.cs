using Violet.Domain.Abstractions;

namespace Violet.Testing;

/// <summary>
/// Test double for <see cref="ICurrentUserAccessor"/>. <c>UserId</c> is
/// mutable so integration tests can flip between tenants (e.g. Alice/Bob)
/// without restarting the host (ADR-009 testing rules).
/// </summary>
public sealed class FakeCurrentUserAccessor : ICurrentUserAccessor
{
    /// <summary>Creates an accessor that initially returns <paramref name="userId"/>.</summary>
    public FakeCurrentUserAccessor(Guid? userId = null)
    {
        UserId = userId;
    }

    /// <inheritdoc />
    public Guid? UserId { get; set; }
}

/// <summary>
/// <c>using var _ = new FakeCurrentUserScope(accessor, bob.Id);</c> — swaps the
/// accessor's user for the duration of a test block and restores on dispose.
/// </summary>
public sealed class FakeCurrentUserScope : IDisposable
{
    private readonly FakeCurrentUserAccessor _accessor;
    private readonly Guid? _previous;

    /// <summary>Creates a scope that sets <paramref name="accessor"/>.UserId to <paramref name="newUserId"/> until disposed.</summary>
    public FakeCurrentUserScope(FakeCurrentUserAccessor accessor, Guid? newUserId)
    {
        _accessor = accessor ?? throw new ArgumentNullException(nameof(accessor));
        _previous = accessor.UserId;
        accessor.UserId = newUserId;
    }

    public void Dispose()
    {
        _accessor.UserId = _previous;
    }
}
