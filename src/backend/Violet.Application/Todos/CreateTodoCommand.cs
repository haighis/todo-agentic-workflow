using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Enums;
using Violet.Domain.Todos;

namespace Violet.Application.Todos;

/// <summary>Creates a todo owned by the current user. Plan-007 T22.</summary>
public sealed record CreateTodoCommand(
    string Title,
    string? Description,
    Guid? ListId,
    Guid? GoalId,
    Priority Priority,
    DateTime? DueDate,
    int SortOrder = 0) : IRequest<TodoItemDto>;

public sealed class CreateTodoValidator : AbstractValidator<CreateTodoCommand>
{
    public CreateTodoValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(FieldMaxLengths.TodoTitle);
        RuleFor(x => x.Description).MaximumLength(FieldMaxLengths.TodoDescription);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class CreateTodoHandler : IRequestHandler<CreateTodoCommand, TodoItemDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public CreateTodoHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<TodoItemDto> Handle(CreateTodoCommand request, CancellationToken cancellationToken)
    {
        if (request.ListId is { } lid)
        {
            var owned = await _db.TodoLists.AnyAsync(l => l.Id == lid, cancellationToken).ConfigureAwait(false);
            if (!owned)
            {
                throw new NotFoundException("TodoList", lid);
            }
        }
        if (request.GoalId is { } gid)
        {
            var owned = await _db.Goals.AnyAsync(g => g.Id == gid, cancellationToken).ConfigureAwait(false);
            if (!owned)
            {
                throw new NotFoundException("Goal", gid);
            }
        }

        var todo = TodoItem.Create(
            _currentUser.Id,
            request.Title.Trim(),
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            request.ListId,
            request.GoalId,
            request.Priority,
            request.DueDate,
            request.SortOrder);

        _db.TodoItems.Add(todo);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TodoItemDto(
            todo.Id, todo.ListId, todo.GoalId, todo.Title, todo.Description,
            todo.IsCompleted, todo.CompletedAt, todo.Priority, todo.DueDate,
            todo.SortOrder, todo.DeferralCount, todo.LastNudgeReason,
            todo.CreatedAt, todo.UpdatedAt);
    }
}
