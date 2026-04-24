using FluentValidation;
using MediatR;
using Violet.Application.Exceptions;
using FluentValidationException = FluentValidation.ValidationException;
using AppValidationException = Violet.Application.Exceptions.ValidationException;

namespace Violet.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that runs every registered
/// <see cref="IValidator{T}"/> against the incoming request and aggregates
/// their failures into a single <see cref="AppValidationException"/>. Plan-007 T3.
/// </summary>
/// <remarks>
/// Registered before <c>LoggingBehavior</c> / <c>MetricsBehavior</c> so an
/// invalid request short-circuits before handler entry and still lands in
/// the logs (as a failure outcome) and the metrics histogram. Multi-validator
/// failures are merged by property name, preserving every message.
/// </remarks>
public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators ?? throw new ArgumentNullException(nameof(validators));
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Fast path — no validators registered for this request type.
        if (!_validators.Any())
        {
            return await next().ConfigureAwait(false);
        }

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(
                _validators.Select(v => v.ValidateAsync(context, cancellationToken)))
            .ConfigureAwait(false);

        var failures = results
            .Where(r => !r.IsValid)
            .SelectMany(r => r.Errors)
            .ToList();

        if (failures.Count == 0)
        {
            return await next().ConfigureAwait(false);
        }

        var errors = failures
            .GroupBy(f => f.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(f => f.ErrorMessage).ToArray());

        throw new AppValidationException(errors);
    }

    // Kept for callers that want to translate a raw FluentValidation exception
    // (e.g. manual invocation outside the pipeline) into the canonical shape.
    // Not wired into the behavior — MediatR sees the typed exception directly.
    internal static AppValidationException FromFluent(FluentValidationException ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        var errors = ex.Errors
            .GroupBy(f => f.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(f => f.ErrorMessage).ToArray());
        return new AppValidationException(errors);
    }
}
