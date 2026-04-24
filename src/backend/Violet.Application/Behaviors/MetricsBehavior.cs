using System.Diagnostics;
using MediatR;
using Prometheus;

namespace Violet.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that records request duration into a single
/// prometheus histogram, labelled by request name and outcome. Plan-007 T4.
/// </summary>
/// <remarks>
/// Prometheus bucket defaults cover 5ms → 10s — tuned for typical handler
/// latencies. The histogram is static to avoid re-creating the metric on
/// every request; registration is idempotent against the default collector
/// registry.
/// </remarks>
public sealed class MetricsBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly Histogram _duration = Metrics.CreateHistogram(
        "mediator_request_duration_seconds",
        "Duration of MediatR request handling, labelled by request type and outcome.",
        new HistogramConfiguration
        {
            LabelNames = new[] { "request", "outcome" },
            Buckets = Histogram.ExponentialBuckets(start: 0.005, factor: 2, count: 12),
        });

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();
        var outcome = "success";
        try
        {
            return await next().ConfigureAwait(false);
        }
        catch
        {
            outcome = "failure";
            throw;
        }
        finally
        {
            stopwatch.Stop();
            _duration.WithLabels(requestName, outcome).Observe(stopwatch.Elapsed.TotalSeconds);
        }
    }
}
