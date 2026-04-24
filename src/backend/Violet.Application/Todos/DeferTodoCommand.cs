using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain;

namespace Violet.Application.Todos;

/// <summary>
/// Pushes a todo's due date to <paramref name="Until"/> and increments
/// <c>DeferralCount</c>. Plan-007 T24.
/// </summary>
public sealed record DeferTodoCommand(Guid Id, DateTime Until) : IRequest<TodoItemDto>;

public sealed class DeferTodoValidator : AbstractValidator<DeferTodoCommand>
{
    public DeferTodoValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Until).NotEqual(default(DateTime));
    }
}

public sealed class DeferTodoHandler : IRequestHandler<DeferTodoCommand, TodoItemDto>
{
    private readonly IVioletDbContext _db;

    public DeferTodoHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<TodoItemDto> Handle(DeferTodoCommand request, CancellationToken cancellationToken)
    {
        var todo = await _db.TodoItems.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (todo is null)
        {
            throw new NotFoundException("TodoItem", request.Id);
        }

        var untilUtc = DateTime.SpecifyKind(request.Until, DateTimeKind.Utc);
        try
        {
            todo.Defer(untilUtc);
        }
        catch (InvalidOperationException ex)
        {
            throw new DomainException(ex.Message);
        }
        catch (ArgumentException ex)
        {
            throw new Violet.Application.Exceptions.ValidationException("until", ex.Message);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TodoItemDto(
            todo.Id, todo.ListId, todo.GoalId, todo.Title, todo.Description,
            todo.IsCompleted, todo.CompletedAt, todo.Priority, todo.DueDate,
            todo.SortOrder, todo.DeferralCount, todo.LastNudgeReason,
            todo.CreatedAt, todo.UpdatedAt);
    }
}
