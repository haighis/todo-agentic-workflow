using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Common;
using Violet.Domain.Enums;
using Violet.Domain.Todos;

namespace Violet.Application.Todos;

/// <summary>
/// Partial update for a todo. Only supplied fields are mutated; the
/// <c>ClearX</c> flags let callers explicitly unset nullable fields.
/// Plan-007 T23.
/// </summary>
public sealed record UpdateTodoCommand(
    Guid Id,
    string? Title = null,
    string? Description = null,
    bool ClearDescription = false,
    Guid? ListId = null,
    bool ClearListId = false,
    Priority? Priority = null,
    DateTime? DueDate = null,
    bool ClearDueDate = false,
    int? SortOrder = null) : IRequest<TodoItemDto>;

public sealed class UpdateTodoValidator : AbstractValidator<UpdateTodoCommand>
{
    public UpdateTodoValidator(Violet.Domain.Abstractions.IClock clock)
    {
        RuleFor(x => x.Id).NotEmpty();
        When(x => x.Title is not null, () =>
        {
            RuleFor(x => x.Title!).NotEmpty().MaximumLength(FieldMaxLengths.TodoTitle);
        });
        When(x => x.Description is not null && !x.ClearDescription, () =>
        {
            RuleFor(x => x.Description!).MaximumLength(FieldMaxLengths.TodoDescription);
        });
        When(x => x.Priority is not null, () =>
        {
            RuleFor(x => x.Priority!.Value).IsInEnum();
        });
        When(x => x.DueDate is not null && !x.ClearDueDate, () =>
        {
            RuleFor(x => x.DueDate!.Value)
                .Must(d => d >= clock.UtcNow.AddDays(-1))
                .WithMessage("Due date must not be more than one day in the past.");
        });
    }
}

public sealed class UpdateTodoHandler : IRequestHandler<UpdateTodoCommand, TodoItemDto>
{
    private readonly IVioletDbContext _db;

    public UpdateTodoHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<TodoItemDto> Handle(UpdateTodoCommand request, CancellationToken cancellationToken)
    {
        var todo = await _db.TodoItems.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (todo is null)
        {
            throw new NotFoundException("TodoItem", request.Id);
        }

        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            todo.Rename(request.Title.Trim());
        }
        if (request.ClearDescription)
        {
            todo.UpdateDescription(null);
        }
        else if (request.Description is not null)
        {
            todo.UpdateDescription(request.Description.Trim());
        }
        if (request.ClearListId)
        {
            todo.SetList(null);
        }
        else if (request.ListId is { } lid)
        {
            var exists = await _db.TodoLists.AnyAsync(l => l.Id == lid, cancellationToken).ConfigureAwait(false);
            if (!exists)
            {
                throw new NotFoundException("TodoList", lid);
            }
            todo.SetList(lid);
        }
        if (request.Priority is { } prio)
        {
            todo.SetPriority(prio);
        }
        if (request.ClearDueDate)
        {
            todo.SetDueDate(null);
        }
        else if (request.DueDate is { } due)
        {
            todo.SetDueDate(due);
        }
        if (request.SortOrder is { } order)
        {
            todo.SetSortOrder(order);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new TodoItemDto(
            todo.Id, todo.ListId, todo.GoalId, todo.Title, todo.Description,
            todo.IsCompleted, todo.CompletedAt, todo.Priority, todo.DueDate,
            todo.SortOrder, todo.DeferralCount, todo.LastNudgeReason,
            todo.CreatedAt, todo.UpdatedAt);
    }
}
