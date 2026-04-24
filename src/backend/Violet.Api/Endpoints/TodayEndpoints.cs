using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Violet.Application.Today;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>GET /api/v1/today</c>. Plan-007 T26.
/// </summary>
public static class TodayEndpoints
{
    public static IEndpointRouteBuilder MapTodayEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/today").WithTags("Today");

        group.MapGet(string.Empty, GetToday)
            .WithName("GetTodayView")
            .Produces<TodayViewDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> GetToday(ISender sender, CancellationToken cancellationToken)
    {
        var view = await sender.Send(new GetTodayViewQuery(), cancellationToken).ConfigureAwait(false);
        return Results.Ok(view);
    }
}
