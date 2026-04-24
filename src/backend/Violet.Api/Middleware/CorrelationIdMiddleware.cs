using System.Diagnostics;
using Serilog.Context;

namespace Violet.Api.Middleware;

/// <summary>
/// Reads the W3C <c>traceparent</c> header (or generates a fresh id when
/// absent), pushes a <c>traceId</c> property onto Serilog's
/// <see cref="LogContext"/> for the lifetime of the request, and echoes the
/// id on the outgoing response as <c>X-Correlation-Id</c>. ADR-007 +
/// plan-007 T5.
/// </summary>
/// <remarks>
/// Registered immediately after <c>UseRouting()</c> so every middleware that
/// logs (auth, exception handler, rate limiter) sees the correlation id.
/// When an ambient <see cref="Activity"/> exists we prefer its
/// <see cref="Activity.TraceId"/> — that keeps Serilog log lines aligned with
/// the OTel span exported to the collector.
/// </remarks>
public sealed class CorrelationIdMiddleware
{
    /// <summary>Response header name carrying the trace id back to callers.</summary>
    public const string CorrelationHeader = "X-Correlation-Id";

    /// <summary>Incoming W3C header name — upstream proxies set this per RFC.</summary>
    public const string TraceparentHeader = "traceparent";

    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = ResolveTraceId(context);

        // Echo on response before headers are flushed. Use OnStarting so the
        // header lands even if a downstream middleware short-circuits with
        // a status write.
        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(CorrelationHeader))
            {
                context.Response.Headers[CorrelationHeader] = traceId;
            }
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("traceId", traceId))
        {
            await _next(context).ConfigureAwait(false);
        }
    }

    private static string ResolveTraceId(HttpContext context)
    {
        // Preferred: the ambient Activity (populated by ASP.NET Core's
        // OpenTelemetry instrumentation). Falls back to any incoming
        // traceparent, then to HttpContext.TraceIdentifier.
        var activity = Activity.Current;
        if (activity is not null && activity.TraceId != default)
        {
            return activity.TraceId.ToHexString();
        }

        if (context.Request.Headers.TryGetValue(TraceparentHeader, out var header)
            && !string.IsNullOrWhiteSpace(header.ToString()))
        {
            // A traceparent is `00-<trace-id>-<span-id>-<flags>`; pull the
            // middle segment when the header is well-formed. Fall back to
            // the raw value if parsing fails — better to propagate a noisy
            // id than to drop the correlation.
            var parts = header.ToString().Split('-');
            if (parts.Length >= 2 && parts[1].Length == 32)
            {
                return parts[1];
            }
            return header.ToString();
        }

        return context.TraceIdentifier;
    }
}
