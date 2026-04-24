using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;
using Violet.Domain.Common;

namespace Violet.Application.Lists;

/// <summary>
/// Partial update for a <c>TodoList</c>. Unspecified fields are preserved.
/// Plan-007 T21.
/// </summary>
public sealed record UpdateListCommand(
    Guid Id,
    string? Name,
    string? Description,
    string? ColorHex,
    bool ClearDescription = false,
    bool ClearColorHex = false) : IRequest<ListDto>;

public sealed class UpdateListValidator : AbstractValidator<UpdateListCommand>
{
    public UpdateListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        When(x => x.Name is not null, () =>
        {
            RuleFor(x => x.Name!).NotEmpty().MaximumLength(FieldMaxLengths.TodoListName);
        });
        When(x => x.Description is not null && !x.ClearDescription, () =>
        {
            RuleFor(x => x.Description!).MaximumLength(FieldMaxLengths.TodoListDescription);
        });
        When(x => !string.IsNullOrWhiteSpace(x.ColorHex), () =>
        {
            RuleFor(x => x.ColorHex!).Matches("^#[0-9A-Fa-f]{6}$");
        });
    }
}

public sealed class UpdateListHandler : IRequestHandler<UpdateListCommand, ListDto>
{
    private readonly IVioletDbContext _db;

    public UpdateListHandler(IVioletDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<ListDto> Handle(UpdateListCommand request, CancellationToken cancellationToken)
    {
        var list = await _db.TodoLists.SingleOrDefaultAsync(l => l.Id == request.Id, cancellationToken)
            .ConfigureAwait(false);
        if (list is null)
        {
            throw new NotFoundException("TodoList", request.Id);
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            list.Rename(request.Name.Trim());
        }
        if (request.ClearDescription)
        {
            list.UpdateDescription(null);
        }
        else if (request.Description is not null)
        {
            list.UpdateDescription(request.Description.Trim());
        }
        if (request.ClearColorHex)
        {
            list.UpdateColor(null);
        }
        else if (!string.IsNullOrWhiteSpace(request.ColorHex))
        {
            list.UpdateColor(request.ColorHex.Trim().ToUpperInvariant());
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ListDto(list.Id, list.Name, list.Description, list.ColorHex, list.CreatedAt, list.UpdatedAt);
    }
}
