using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Violet.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that emits a structured start/finish log for
/// every request. Plan-007 T4.
/// </summary>
/// <remarks>
/// Start log is Debug (avoids doubling log volume in prod); finish log is
/// Information with the elapsed milliseconds and outcome <c>success</c> /
/// <c>failure</c>. Exceptions are re-thrown unchanged; logging their type
/// keeps handler code free of try/catch/log noise.
/// </remarks>
public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        _logger.LogDebug("MediatR request {RequestName} starting", requestName);

        var stopwatch = Stopwatch.StartNew();
        try
        {
            var response = await next().ConfigureAwait(false);
            stopwatch.Stop();
            _logger.LogInformation(
                "MediatR request {RequestName} completed in {ElapsedMs}ms outcome={Outcome}",
                requestName, stopwatch.ElapsedMilliseconds, "success");
            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            _logger.LogWarning(
                ex,
                "MediatR request {RequestName} failed in {ElapsedMs}ms outcome={Outcome} exception={ExceptionType}",
                requestName, stopwatch.ElapsedMilliseconds, "failure", ex.GetType().Name);
            throw;
        }
    }
}
