using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Violet.Api.OpenApi;
using Violet.Application.Conversations;
using Violet.Domain.Conversations;
using Violet.Domain.Enums;

namespace Violet.Api.Endpoints;

/// <summary>
/// Non-streaming <c>/api/v1/conversations</c> endpoints. Plan-007 T27.
/// The SSE <c>POST /{id}/messages</c> endpoint is hosted by the Python
/// agent sidecar (plan-001) — Traefik routes that exact path away from
/// this service.
/// </summary>
public static class ConversationEndpoints
{
    public static IEndpointRouteBuilder MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/conversations").WithTags("Conversations");

        group.MapGet(string.Empty, GetConversations)
            .WithName("GetConversations")
            .Produces<PagedResult<ConversationSummaryDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost(string.Empty, CreateConversation)
            .WithName("CreateConversation")
            .Produces<ConversationDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}", GetConversationById)
            .WithName("GetConversationById")
            .Produces<ConversationDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetConversations(
        ISender sender,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetConversationsQuery(page, pageSize), cancellationToken)
            .ConfigureAwait(false);
        var envelope = new PagedResult<ConversationSummaryDto>(
            result.Items, result.Page, result.PageSize, result.TotalCount, null);
        return Results.Ok(envelope);
    }

    private static async Task<IResult> CreateConversation(
        [FromBody] CreateConversationRequest? body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var type = body?.Type ?? ConversationType.Chat;
        var dto = await sender.Send(new CreateConversationCommand(type), cancellationToken)
            .ConfigureAwait(false);
        return Results.Created($"/api/v1/conversations/{dto.Id}", dto);
    }

    private static async Task<IResult> GetConversationById(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<Conversation>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new GetConversationByIdQuery(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    public sealed record CreateConversationRequest(ConversationType? Type);
}
