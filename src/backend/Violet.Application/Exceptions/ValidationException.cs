namespace Violet.Application.Exceptions;

/// <summary>
/// Thrown by <c>ValidationBehavior</c> when a FluentValidation run surfaces
/// one or more validator failures against the MediatR request. Carries the
/// canonical <see cref="Errors"/> dictionary that the
/// <c>ExceptionToProblemDetailsHandler</c> surfaces as RFC 7807's
/// <c>errors</c> field (422 Unprocessable Entity). Plan-007 T7.
/// </summary>
public sealed class ValidationException : Exception
{
    /// <summary>
    /// Field-path → human-readable message list. Keyed by the FluentValidation
    /// property name so clients can bind errors back to specific form fields.
    /// Never null; an empty dictionary is legal but unusual (means the caller
    /// threw explicitly without any FluentValidation failure — still 422).
    /// </summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    public ValidationException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.")
    {
        ArgumentNullException.ThrowIfNull(errors);
        Errors = new Dictionary<string, string[]>(errors);
    }

    public ValidationException(string field, string message)
        : this(new Dictionary<string, string[]>
        {
            [field ?? throw new ArgumentNullException(nameof(field))] = new[]
            {
                message ?? throw new ArgumentNullException(nameof(message)),
            },
        })
    {
    }
}
