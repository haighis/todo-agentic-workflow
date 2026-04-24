using Violet.Application.Abstractions;

namespace Violet.Api.Auth;

/// <summary>
/// Combined implementation of <see cref="IUserImpersonationScope"/> (writer)
/// and <see cref="IUserImpersonationContext"/> (reader). Backed by an
/// <see cref="AsyncLocal{T}"/> stack so async continuations in the same
/// logical flow observe the impersonated user, and dispose order is LIFO.
/// ADR-006 §<c>ICurrentUser</c> service — background-job path.
/// </summary>
public sealed class UserImpersonationScope : IUserImpersonationScope, IUserImpersonationContext
{
    // Use an immutable linked-list so values flow with the AsyncLocal across
    // awaits without being mutated mid-flight by a sibling scope.
    private static readonly AsyncLocal<Frame?> _current = new();

    /// <inheritdoc />
    public Guid? CurrentOwnerId => _current.Value?.OwnerId;

    /// <inheritdoc />
    public IDisposable Impersonate(Guid ownerId)
    {
        if (ownerId == Guid.Empty)
        {
            throw new ArgumentException("Owner id must not be Guid.Empty.", nameof(ownerId));
        }

        var previous = _current.Value;
        var frame = new Frame(ownerId, previous);
        _current.Value = frame;
        return new Token(frame, previous);
    }

    private sealed record Frame(Guid OwnerId, Frame? Previous);

    private sealed class Token : IDisposable
    {
        private readonly Frame _frame;
        private readonly Frame? _previous;
        private bool _disposed;

        public Token(Frame frame, Frame? previous)
        {
            _frame = frame;
            _previous = previous;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            // Only pop if nobody else pushed on top without disposing first.
            // If they did, leave the stack alone — their Dispose will unwind
            // back to our frame, at which point we would already be gone.
            if (ReferenceEquals(_current.Value, _frame))
            {
                _current.Value = _previous;
            }
        }
    }
}
