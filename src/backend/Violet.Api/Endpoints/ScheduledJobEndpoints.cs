using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Violet.Api.OpenApi;
using Violet.Application.ScheduledJobs;
using Violet.Domain.Enums;
using Violet.Domain.Scheduling;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>/api/v1/scheduled-jobs</c> endpoints. Plan-007 T31.
/// </summary>
public static class ScheduledJobEndpoints
{
    public static IEndpointRouteBuilder MapScheduledJobEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/scheduled-jobs").WithTags("ScheduledJobs");

        group.MapGet(string.Empty, GetScheduledJobs)
            .WithName("GetScheduledJobs")
            .Produces<PagedResult<ScheduledJobDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost(string.Empty, CreateScheduledJob)
            .WithName("CreateScheduledJob")
            .Produces<ScheduledJobDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", CancelScheduledJob)
            .WithName("CancelScheduledJob")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetScheduledJobs(
        ISender sender,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetScheduledJobsQuery(page, pageSize), cancellationToken)
            .ConfigureAwait(false);
        var envelope = new PagedResult<ScheduledJobDto>(
            result.Items, result.Page, result.PageSize, result.TotalCount, null);
        return Results.Ok(envelope);
    }

    private static async Task<IResult> CancelScheduledJob(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<ScheduledJob>(http, id, cancellationToken).ConfigureAwait(false);
        await sender.Send(new CancelScheduledJobCommand(id), cancellationToken).ConfigureAwait(false);
        return Results.NoContent();
    }

    private static async Task<IResult> CreateScheduledJob(
        [FromBody] CreateScheduledJobRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var dto = await sender.Send(new CreateScheduledJobCommand(
                body.ScheduledFor,
                body.JobType,
                body.TemplateId,
                body.Channel,
                body.TemplateData ?? new Dictionary<string, string>(),
                body.RelatedEntityId), cancellationToken)
            .ConfigureAwait(false);
        return Results.Created($"/api/v1/scheduled-jobs/{dto.Id}", dto);
    }

    public sealed record CreateScheduledJobRequest(
        DateTimeOffset ScheduledFor,
        ScheduledJobType JobType,
        string TemplateId,
        Channel Channel,
        Dictionary<string, string>? TemplateData,
        Guid? RelatedEntityId);
}
