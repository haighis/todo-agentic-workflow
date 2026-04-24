using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Lists;

/// <summary>
/// Hard-deletes a <c>TodoList</c>. Plan-007 T21.
/// </summary>
public sealed record DeleteListCommand(Guid Id) : IRequest;

public sealed class DeleteListHandler : IRequestHandler<DeleteListCommand>
{
    private readonly IVioletDbContext _db;

    public DeleteListHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task Handle(DeleteListCommand request, CancellationToken cancellationToken)
    {
        var list = await _db.TodoLists.SingleOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (list is null)
        {
            throw new NotFoundException("TodoList", request.Id);
        }

        _db.TodoLists.Remove(list);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
