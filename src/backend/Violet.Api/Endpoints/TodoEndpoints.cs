using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Violet.Api.OpenApi;
using Violet.Application.Todos;
using Violet.Domain.Enums;
using Violet.Domain.Todos;

namespace Violet.Api.Endpoints;

/// <summary>
/// <c>/api/v1/todos</c> aggregate endpoints. Plan-007 T22–T24.
/// </summary>
public static class TodoEndpoints
{
    public static IEndpointRouteBuilder MapTodoEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapApiV1Group().MapGroup("/todos").WithTags("Todos");

        group.MapGet(string.Empty, GetTodos)
            .WithName("GetTodos")
            .Produces<PagedResult<TodoItemDto>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost(string.Empty, CreateTodo)
            .WithName("CreateTodo")
            .Produces<TodoItemDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/{id:guid}", GetTodoById)
            .WithName("GetTodoById")
            .Produces<TodoItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPatch("/{id:guid}", UpdateTodo)
            .WithName("UpdateTodo")
            .Produces<TodoItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapDelete("/{id:guid}", DeleteTodo)
            .WithName("DeleteTodo")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/complete", CompleteTodo)
            .WithName("CompleteTodo")
            .Produces<TodoItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/defer", DeferTodo)
            .WithName("DeferTodo")
            .Produces<TodoItemDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

    private static async Task<IResult> GetTodos(
        HttpContext http,
        ISender sender,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] Priority? priority = null,
        [FromQuery] Guid? listId = null,
        [FromQuery] Guid? goalId = null,
        [FromQuery] string? search = null,
        [FromQuery] string? dueOn = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] bool unlistedOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseEnum<TodoStatusFilter>(status, TodoStatusFilter.Active, out var statusValue))
        {
            return Results.Problem(title: "Unknown status", detail: $"Unknown value '{status}'.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        if (!TryParseEnum<DueOnFilter?>(dueOn, null, out var dueOnValue))
        {
            return Results.Problem(title: "Unknown dueOn", detail: $"Unknown value '{dueOn}'.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        if (!TryParseEnum<TodoSortBy>(sortBy, TodoSortBy.CreatedAt, out var sortByValue))
        {
            return Results.Problem(title: "Unknown sortBy", detail: $"Unknown value '{sortBy}'.",
                statusCode: StatusCodes.Status400BadRequest);
        }
        if (!TryParseEnum<SortDirection>(sortDir, SortDirection.Desc, out var sortDirValue))
        {
            return Results.Problem(title: "Unknown sortDir", detail: $"Unknown value '{sortDir}'.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var result = await sender
            .Send(new GetTodosQuery(
                page, pageSize, statusValue, priority, listId, goalId, search, dueOnValue,
                sortByValue, sortDirValue, unlistedOnly), cancellationToken)
            .ConfigureAwait(false);

        http.Response.Headers["X-Total-Count"] =
            result.TotalCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var envelope = new PagedResult<TodoItemDto>(result.Items, result.Page, result.PageSize, result.TotalCount, null);
        return Results.Ok(envelope);
    }

    private static async Task<IResult> CreateTodo(
        [FromBody] CreateTodoRequest body,
        ISender sender,
        CancellationToken cancellationToken)
    {
        var dto = await sender
            .Send(new CreateTodoCommand(
                    body.Title,
                    body.Description,
                    body.ListId,
                    body.GoalId,
                    body.Priority ?? Priority.None,
                    body.DueDate,
                    body.SortOrder ?? 0),
                cancellationToken)
            .ConfigureAwait(false);
        return Results.Created($"/api/v1/todos/{dto.Id}", dto);
    }

    private static async Task<IResult> GetTodoById(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<TodoItem>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new GetTodoByIdQuery(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> UpdateTodo(
        Guid id,
        [FromBody] UpdateTodoRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<TodoItem>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender
            .Send(new UpdateTodoCommand(
                    id,
                    body.Title,
                    body.Description,
                    body.ClearDescription,
                    body.ListId,
                    body.ClearListId,
                    body.Priority,
                    body.DueDate,
                    body.ClearDueDate,
                    body.SortOrder),
                cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DeleteTodo(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<TodoItem>(http, id, cancellationToken).ConfigureAwait(false);
        await sender.Send(new DeleteTodoCommand(id), cancellationToken).ConfigureAwait(false);
        return Results.NoContent();
    }

    private static async Task<IResult> CompleteTodo(
        Guid id,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<TodoItem>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new CompleteTodoCommand(id), cancellationToken).ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static async Task<IResult> DeferTodo(
        Guid id,
        [FromBody] DeferTodoRequest body,
        ISender sender,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        await ListEndpoints.EnforceOwnerAsync<TodoItem>(http, id, cancellationToken).ConfigureAwait(false);
        var dto = await sender.Send(new DeferTodoCommand(id, body.Until.UtcDateTime), cancellationToken)
            .ConfigureAwait(false);
        return Results.Ok(dto);
    }

    private static bool TryParseEnum<T>(string? raw, T defaultValue, out T value)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            value = defaultValue;
            return true;
        }
        var underlying = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        if (Enum.TryParse(underlying, raw, ignoreCase: true, out var parsed))
        {
            value = (T)parsed;
            return true;
        }
        value = defaultValue;
        return false;
    }

    public sealed record CreateTodoRequest(
        string Title,
        string? Description,
        Guid? ListId,
        Guid? GoalId,
        Priority? Priority,
        DateTime? DueDate,
        int? SortOrder);

    public sealed record UpdateTodoRequest(
        string? Title,
        string? Description,
        bool ClearDescription,
        Guid? ListId,
        bool ClearListId,
        Priority? Priority,
        DateTime? DueDate,
        bool ClearDueDate,
        int? SortOrder);

    public sealed record DeferTodoRequest(DateTimeOffset Until);
}
