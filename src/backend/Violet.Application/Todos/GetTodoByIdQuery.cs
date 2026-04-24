using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Todos;

/// <summary>Loads a single todo under the current user's filter. Plan-007 T23.</summary>
public sealed record GetTodoByIdQuery(Guid Id) : IRequest<TodoItemDto>;

public sealed class GetTodoByIdHandler : IRequestHandler<GetTodoByIdQuery, TodoItemDto>
{
    private readonly IVioletDbContext _db;

    public GetTodoByIdHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<TodoItemDto> Handle(GetTodoByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await _db.TodoItems
            .Where(t => t.Id == request.Id)
            .Select(t => new TodoItemDto(
                t.Id, t.ListId, t.GoalId, t.Title, t.Description,
                t.IsCompleted, t.CompletedAt, t.Priority, t.DueDate,
                t.SortOrder, t.DeferralCount, t.LastNudgeReason,
                t.CreatedAt, t.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (dto is null)
        {
            throw new NotFoundException("TodoItem", request.Id);
        }
        return dto;
    }
}
