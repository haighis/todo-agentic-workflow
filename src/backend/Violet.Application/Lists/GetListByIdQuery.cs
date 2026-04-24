using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Lists;

/// <summary>
/// Loads a single <c>TodoList</c> by id under the current user's filter.
/// Missing or cross-user → <see cref="NotFoundException"/>.
/// Plan-007 T21.
/// </summary>
public sealed record GetListByIdQuery(Guid Id) : IRequest<ListDto>;

public sealed class GetListByIdHandler : IRequestHandler<GetListByIdQuery, ListDto>
{
    private readonly IVioletDbContext _db;

    public GetListByIdHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<ListDto> Handle(GetListByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await _db.TodoLists
            .Where(l => l.Id == request.Id)
            .Select(l => new ListDto(l.Id, l.Name, l.Description, l.ColorHex, l.CreatedAt, l.UpdatedAt))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (dto is null)
        {
            throw new NotFoundException("TodoList", request.Id);
        }
        return dto;
    }
}
