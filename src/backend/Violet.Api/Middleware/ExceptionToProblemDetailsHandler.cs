using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Violet.Application.Exceptions;
using Violet.Domain;
using AppValidationException = Violet.Application.Exceptions.ValidationException;

namespace Violet.Api.Middleware;

/// <summary>
/// Global exception handler that translates every typed application/domain
/// exception into an RFC 7807 <see cref="ProblemDetails"/> response. Plan-007 T8.
/// </summary>
/// <remarks>
/// Mapping:
/// <list type="bullet">
///   <item><see cref="NotFoundException"/> → 404 <c>not-found</c></item>
///   <item><see cref="AppValidationException"/> → 422 <c>validation</c> with <c>errors</c> dictionary</item>
///   <item><see cref="ConflictException"/> → 409 <c>conflict</c></item>
///   <item><see cref="DomainException"/> → 409 <c>conflict</c> (same semantics)</item>
///   <item><see cref="ForbiddenException"/> → 403 <c>forbidden</c></item>
///   <item>anything else → 500 <c>internal</c> (detail suppressed in non-dev envs)</item>
/// </list>
/// Every response carries the canonical <c>traceId</c> in the extensions
/// bag — populated by the <see cref="ProblemDetailsCustomization"/> that
/// <c>Program.cs</c> registers via <c>AddProblemDetails</c>.
/// </remarks>
public sealed class ExceptionToProblemDetailsHandler : IExceptionHandler
{
    private readonly ILogger<ExceptionToProblemDetailsHandler> _logger;
    private readonly IProblemDetailsService _problemDetailsService;

    public ExceptionToProblemDetailsHandler(
        ILogger<ExceptionToProblemDetailsHandler> logger,
        IProblemDetailsService problemDetailsService)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _problemDetailsService = problemDetailsService
            ?? throw new ArgumentNullException(nameof(problemDetailsService));
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, type, title, detail, extensions) = Map(exception);
        httpContext.Response.StatusCode = status;

        if (status >= 500)
        {
            _logger.LogError(exception, "Unhandled exception surfaced to ProblemDetails handler");
        }
        else
        {
            _logger.LogDebug(exception,
                "Handled exception mapped to {Status} {Type}", status, type);
        }

        var problem = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = status,
            Detail = detail,
            Instance = httpContext.Request.Path,
        };

        if (extensions is not null)
        {
            foreach (var kv in extensions)
            {
                problem.Extensions[kv.Key] = kv.Value;
            }
        }

        problem.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        }).ConfigureAwait(false);
    }

    private static (int Status, string Type, string Title, string? Detail, IDictionary<string, object?>? Extensions)
        Map(Exception ex) => ex switch
        {
            NotFoundException notFound => (
                StatusCodes.Status404NotFound,
                ProblemTypes.NotFound,
                "Resource not found",
                notFound.Message,
                null),
            AppValidationException validation => (
                StatusCodes.Status422UnprocessableEntity,
                ProblemTypes.Validation,
                "One or more validation errors occurred",
                validation.Message,
                new Dictionary<string, object?>
                {
                    ["errors"] = validation.Errors,
                }),
            ConflictException conflict => (
                StatusCodes.Status409Conflict,
                ProblemTypes.Conflict,
                "Conflict",
                conflict.Message,
                null),
            DomainException domain => (
                StatusCodes.Status409Conflict,
                ProblemTypes.Conflict,
                "Conflict",
                domain.Message,
                null),
            ForbiddenException forbidden => (
                StatusCodes.Status403Forbidden,
                ProblemTypes.Forbidden,
                "Forbidden",
                forbidden.Message,
                null),
            _ => (
                StatusCodes.Status500InternalServerError,
                ProblemTypes.Internal,
                "An unexpected error occurred",
                null,
                null),
        };
}
