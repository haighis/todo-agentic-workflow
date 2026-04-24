using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Todos;

/// <summary>Hard-deletes a todo. Plan-007 T23.</summary>
public sealed record DeleteTodoCommand(Guid Id) : IRequest;

public sealed class DeleteTodoHandler : IRequestHandler<DeleteTodoCommand>
{
    private readonly IVioletDbContext _db;

    public DeleteTodoHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task Handle(DeleteTodoCommand request, CancellationToken cancellationToken)
    {
        var todo = await _db.TodoItems.SingleOrDefaultAsync(t => t.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (todo is null)
        {
            throw new NotFoundException("TodoItem", request.Id);
        }
        _db.TodoItems.Remove(todo);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
