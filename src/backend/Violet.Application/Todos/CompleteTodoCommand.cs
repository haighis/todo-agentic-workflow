using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain;
using Violet.Domain.Abstractions;

namespace Violet.Application.Todos;

/// <summary>
/// Marks a todo complete. Re-completing an already-completed todo raises
/// <see cref="DomainException"/> → 409 Conflict. Plan-007 T24.
/// </summary>
public sealed record CompleteTodoCommand(Guid Id) : IRequest<TodoItemDto>;

public sealed class CompleteTodoHandler : IRequestHandler<CompleteTodoCommand, TodoItemDto>
{
    private readonly IVioletDbContext _db;
    private readonly IClock _clock;

    public CompleteTodoHandler(IVioletDbContext db, IClock clock)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public async Task<TodoItemDto> Handle(CompleteTodoCommand request, CancellationToken cancellationToken)
    {
        var todo = await _db.TodoItems.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (todo is null)
        {
            throw new NotFoundException("TodoItem", request.Id);
        }

        try
        {
            todo.Complete(_clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            throw new DomainException(ex.Message);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TodoItemDto(
            todo.Id, todo.ListId, todo.GoalId, todo.Title, todo.Description,
            todo.IsCompleted, todo.CompletedAt, todo.Priority, todo.DueDate,
            todo.SortOrder, todo.DeferralCount, todo.LastNudgeReason,
            todo.CreatedAt, todo.UpdatedAt);
    }
}
