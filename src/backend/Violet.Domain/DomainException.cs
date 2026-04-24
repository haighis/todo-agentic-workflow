namespace Violet.Domain;

/// <summary>
/// Thrown by aggregate state-transition methods when invariants would be
/// violated (e.g. completing an already-completed todo, deferring past a
/// deadline rule). Mapped to 409 by the API's
/// <c>ExceptionToProblemDetailsHandler</c>. Plan-007 T7.
/// </summary>
/// <remarks>
/// Lives in <c>Violet.Domain</c> so aggregate methods can throw without
/// referencing the Application layer. The API exception handler treats it
/// identically to <c>ConflictException</c> (409) because both describe
/// "the operation cannot be performed in the current state".
/// </remarks>
public sealed class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("Domain exception message is required.", nameof(message));
        }
    }
}
