using System.Globalization;
using Microsoft.AspNetCore.Http;
using Prometheus;

namespace Violet.Api.Endpoints.Filters;

/// <summary>
/// Endpoint filter that emits the IETF <c>Deprecation</c> and <c>Sunset</c>
/// headers on every response and increments a counter metric. Plan-007 T14.
/// No v1 route uses this; an opt-in test locks the behaviour so later
/// deprecation work plugs in safely.
/// </summary>
public sealed class DeprecationHeadersFilter : IEndpointFilter
{
    private static readonly Counter _calls = Metrics.CreateCounter(
        "deprecated_endpoint_calls_total",
        "Count of calls to deprecated endpoints, labelled by route template.",
        new CounterConfiguration { LabelNames = new[] { "route" } });

    private readonly DateTimeOffset _sunset;
    private readonly string _reason;

    public DeprecationHeadersFilter(DateTimeOffset sunset, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("Reason is required.", nameof(reason));
        }
        _sunset = sunset;
        _reason = reason;
    }

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        // Use OnStarting so the headers land even if the handler short-circuits
        // with a bare status write. Capture locals to avoid closure allocations
        // reading mutable filter state.
        var sunset = _sunset;
        var reason = _reason;
        var route = http.GetEndpoint()?.DisplayName ?? http.Request.Path.ToString();

        http.Response.OnStarting(() =>
        {
            http.Response.Headers["Deprecation"] = "true";
            http.Response.Headers["Sunset"] = sunset.ToString("r", CultureInfo.InvariantCulture);
            // IETF draft "Deprecation HTTP Response Header Field" suggests a
            // free-form `Link`-carried reason; we use a plain `Deprecation-Reason`
            // header (non-standard but trivially parseable) until that RFC ships.
            http.Response.Headers["Deprecation-Reason"] = reason;
            return Task.CompletedTask;
        });

        _calls.WithLabels(route).Inc();

        return await next(context).ConfigureAwait(false);
    }
}
