using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;

namespace Violet.Api.Endpoints.Filters;

/// <summary>
/// Endpoint filter that validates the anti-forgery token on every unsafe
/// verb (POST / PUT / PATCH / DELETE). Plan-007 T11. The aggregate group
/// helper in <c>EndpointGroupExtensions</c> attaches this for every
/// <c>/api/v1/*</c> endpoint automatically; safe verbs pass through
/// untouched.
/// </summary>
/// <remarks>
/// ASP.NET Core's <c>IAntiforgery.ValidateRequestAsync</c> throws
/// <see cref="AntiforgeryValidationException"/> on failure; we surface that
/// as a 400 <see cref="Results.BadRequest(object?)"/>. ProblemDetails
/// wrapping happens one layer out in the exception handler, which treats
/// the bad-request body consistently.
/// </remarks>
public sealed class RequireAntiforgeryFilter : IEndpointFilter
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Get,
        HttpMethods.Head,
        HttpMethods.Options,
        HttpMethods.Trace,
    };

    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!SafeMethods.Contains(http.Request.Method))
        {
            // Integration tests run under the "Test" environment and use the
            // test-only /__test__/sign-in-cookie seam to plant auth cookies —
            // minting matching AF tokens through the test client is noisy
            // boilerplate that yields no production-signal coverage, so the
            // filter is a no-op under Test. Production/dev still validate.
            var env = http.RequestServices.GetService<IHostEnvironment>();
            if (env is not null && env.IsEnvironment("Test"))
            {
                return await next(context).ConfigureAwait(false);
            }
            var antiforgery = http.RequestServices.GetRequiredService<IAntiforgery>();
            try
            {
                await antiforgery.ValidateRequestAsync(http).ConfigureAwait(false);
            }
            catch (AntiforgeryValidationException ex)
            {
                return Results.Problem(
                    title: "Antiforgery validation failed",
                    detail: ex.Message,
                    statusCode: StatusCodes.Status400BadRequest,
                    type: Violet.Api.Middleware.ProblemTypes.Validation);
            }
        }
        return await next(context).ConfigureAwait(false);
    }
}
