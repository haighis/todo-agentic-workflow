using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Violet.Api.Auth;
using Violet.Api.OpenApi;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Application.Lists;
using Violet.Domain.Todos;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>/api/v1/lists</c> aggregate endpoints. Plan-007 T21.
/// </summary>
public static class ListEndpoints
{
    public static IEndpointRouteBuilder MapListEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/lists").WithTags("Lists");

        group.MapGet(string.Empty, GetLists)
            .WithName("GetLists")
            .Produces<PagedResult<ListDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapPost(string.Empty, CreateList)
            .WithName("CreateList")
            .Produces<ListDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetListById)
            .WithName("GetListById")
            .Produces<ListDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateList)
            .WithName("UpdateList")
            .Produces<ListDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", DeleteList)
            .WithName("DeleteList")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetLists(
        ISender sender,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var result = await sender
            .Send(new GetListsQuery(page, pageSize, search), cancellationToken)
            .ConfigureAwait(false);

        var envelope = new PagedResult<ListDto>(result.Items, result.Page, result.PageSize, result.TotalCount, null);
        return Results.Ok(envelope);
    }

    private static async Task<IResult> CreateList(
        [FromBody] CreateListRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var dto = await sender
            .Send(new CreateListCommand(body.Name, body.Description, body.ColorHex), cancellationToken)
            .ConfigureAwait(false);
        return Results.Created($"/api/v1/lists/{dto.Id}", dto);
    }

    private static async Task<IResult> GetListById(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await EnforceOwnerAsync<TodoList>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new GetListByIdQuery(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> UpdateList(
        Guid id,
        [FromBody] UpdateListRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await EnforceOwnerAsync<TodoList>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(
                new UpdateListCommand(
                    id,
                    body.Name,
                    body.Description,
                    body.ColorHex,
                    body.ClearDescription,
                    body.ClearColorHex),
                cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DeleteList(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await EnforceOwnerAsync<TodoList>(http, id, cancellationToken).ConfigureAwait(false);
        await sender.Send(new DeleteListCommand(id), cancellationToken).ConfigureAwait(false);
        return Results.NoContent();
    }

    /// <summary>
    /// Route-level owner enforcement. The policy-based dispatcher plumbs an
    /// <c>IOwnedByUser</c> resource into the requirement handler — but the
    /// MVP endpoints use the <see cref="OwnerLookup"/> service directly so
    /// each route is self-contained. 404 (not 403) on unknown-id keeps the
    /// enumeration-oracle defense — per ADR-007 we deliberately collapse
    /// "wrong owner" and "nonexistent" into <see cref="NotFoundException"/>.
    /// </summary>
    internal static async Task EnforceOwnerAsync<TEntity>(
        HttpContext http,
        Guid id,
        CancellationToken cancellationToken)
        where TEntity : class
    {
        var currentUser = http.RequestServices.GetRequiredService<ICurrentUser>();
        if (!currentUser.IsAuthenticated)
        {
            throw new ForbiddenException("No authenticated caller.");
        }
        var lookup = http.RequestServices.GetRequiredService<OwnerLookup>();
        var owned = await lookup.IsOwnerAsync(typeof(TEntity), id, cancellationToken)
            .ConfigureAwait(false);
        if (!owned)
        {
            throw new NotFoundException(typeof(TEntity).Name, id);
        }
    }

    public sealed record CreateListRequest(string Name, string? Description, string? ColorHex);

    public sealed record UpdateListRequest(
        string? Name,
        string? Description,
        bool ClearDescription,
        string? ColorHex,
        bool ClearColorHex);
}
