using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Violet.Application.Me;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>GET/PATCH /api/v1/me</c>. Plan-007 T20.
/// </summary>
public static class MeEndpoints
{
    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/me").WithTags("Me");

        group.MapGet(string.Empty, GetMe)
            .WithName("GetCurrentUser")
            .Produces<UserProfileDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch(string.Empty, PatchMe)
            .WithName("UpdateCurrentUser")
            .Produces<UserProfileDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> GetMe(ISender sender, CancellationToken cancellationToken)
    {
        var profile = await sender.Send(new GetCurrentUserQuery(), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(profile);
    }

    private static async Task<IResult> PatchMe(
        [FromBody] UpdateMeRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var profile = await sender
            .Send(new UpdateCurrentUserCommand(body.DisplayName, body.IanaTimeZone), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(profile);
    }

    /// <summary>Wire shape for <c>PATCH /api/v1/me</c>.</summary>
    public sealed record UpdateMeRequest(string? DisplayName, string? IanaTimeZone);
}
