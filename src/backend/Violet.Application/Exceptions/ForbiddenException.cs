namespace Violet.Application.Exceptions;

/// <summary>
/// Thrown when a caller is authenticated but lacks permission to perform the
/// operation (e.g. cross-user ownership violation on the <c>/internal/*</c>
/// surface). Mapped to 403 by the <c>ExceptionToProblemDetailsHandler</c>.
/// Plan-007 T7.
/// </summary>
public sealed class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Forbidden message is required.", nameof(message));
        }
    }
}
