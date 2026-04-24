using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Violet.Api.Middleware;

/// <summary>
/// Wires the <c>AddProblemDetails</c> customization that injects a
/// <c>traceId</c> into every emitted <see cref="ProblemDetails"/>. Plan-007 T9.
/// </summary>
public static class ProblemDetailsTraceIdExtensions
{
    public static IServiceCollection AddVioletProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = ctx =>
            {
                var traceId = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
                ctx.ProblemDetails.Extensions["traceId"] = traceId;
                // Populate Instance if unset — callers that hand-build a
                // ProblemDetails via Results.Problem(...) frequently omit it.
                ctx.ProblemDetails.Instance ??= ctx.HttpContext.Request.Path;
                // Apply canonical type URIs when the caller left them blank
                // and we can infer intent from the status code.
                if (string.IsNullOrEmpty(ctx.ProblemDetails.Type))
                {
                    ctx.ProblemDetails.Type = ctx.ProblemDetails.Status switch
                    {
                        StatusCodes.Status404NotFound => ProblemTypes.NotFound,
                        StatusCodes.Status409Conflict => ProblemTypes.Conflict,
                        StatusCodes.Status403Forbidden => ProblemTypes.Forbidden,
                        StatusCodes.Status401Unauthorized => ProblemTypes.Unauthorized,
                        StatusCodes.Status422UnprocessableEntity => ProblemTypes.Validation,
                        StatusCodes.Status429TooManyRequests => ProblemTypes.TooManyRequests,
                        _ => ProblemTypes.Internal,
                    };
                }
            };
        });
        return services;
    }
}
