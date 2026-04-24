using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Violet.Api.OpenApi;
using Violet.Application.Goals;
using Violet.Domain.Goals;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>/api/v1/goals</c> aggregate endpoints. Plan-007 T25.
/// </summary>
public static class GoalEndpoints
{
    public static IEndpointRouteBuilder MapGoalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/goals").WithTags("Goals");

        group.MapGet(string.Empty, GetGoals)
            .WithName("GetGoals")
            .Produces<PagedResult<GoalDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost(string.Empty, CreateGoal)
            .WithName("CreateGoal")
            .Produces<GoalDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetGoalById)
            .WithName("GetGoalById")
            .Produces<GoalDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateGoal)
            .WithName("UpdateGoal")
            .Produces<GoalDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost("/{id:guid}/decompose", DecomposeGoal)
            .WithName("DecomposeGoal")
            .Produces<GoalDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetGoals(
        ISender sender,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetGoalsQuery(page, pageSize, search), cancellationToken)
            .ConfigureAwait(false);
        var envelope = new PagedResult<GoalDto>(result.Items, result.Page, result.PageSize, result.TotalCount, null);
        return Results.Ok(envelope);
    }

    private static async Task<IResult> CreateGoal(
        [FromBody] CreateGoalRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var dto = await sender.Send(
                new CreateGoalCommand(body.Title, body.Description, body.TargetDate), cancellationToken)
            .ConfigureAwait(false);
        return Results.Created($"/api/v1/goals/{dto.Id}", dto);
    }

    private static async Task<IResult> GetGoalById(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<Goal>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new GetGoalByIdQuery(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> UpdateGoal(
        Guid id,
        [FromBody] UpdateGoalRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<Goal>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new UpdateGoalCommand(
                id, body.Title, body.Description, body.ClearDescription,
                body.TargetDate, body.ClearTargetDate), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DecomposeGoal(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        // TODO(plan-001): replace the stubbed DecomposeGoalHandler with a call
        // into the agent sidecar. For Sprint 3 the handler just records the
        // decomposition timestamp and returns the goal DTO with an empty
        // decomposedTodoIds list.
        await ListEndpoints.EnforceOwnerAsync<Goal>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new DecomposeGoalCommand(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    public sealed record CreateGoalRequest(string Title, string? Description, DateTime? TargetDate);

    public sealed record UpdateGoalRequest(
        string? Title,
        string? Description,
        bool ClearDescription,
        DateTime? TargetDate,
        bool ClearTargetDate);
}
