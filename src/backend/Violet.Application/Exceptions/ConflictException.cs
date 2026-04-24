namespace Violet.Application.Exceptions;

/// <summary>
/// Thrown when a handler would produce a state that conflicts with an
/// existing resource (duplicate unique key, concurrent-update collision,
/// etc.). Mapped to 409 by the <c>ExceptionToProblemDetailsHandler</c>.
/// Plan-007 T7.
/// </summary>
public sealed class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Conflict message is required.", nameof(message));
        }
    }
}
