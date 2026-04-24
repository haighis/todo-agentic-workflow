using FluentValidation;
using MediatR;
using Violet.Application.Abstractions;
using Violet.Domain.Common;
using Violet.Domain.Todos;

namespace Violet.Application.Lists;

/// <summary>
/// Creates a new <c>TodoList</c> for the current user. Plan-007 T21.
/// </summary>
public sealed record CreateListCommand(
    string Name,
    string? Description,
    string? ColorHex) : IRequest<ListDto>;

public sealed class CreateListValidator : AbstractValidator<CreateListCommand>
{
    public CreateListValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(FieldMaxLengths.TodoListName);
        RuleFor(x => x.Description).MaximumLength(FieldMaxLengths.TodoListDescription);
        RuleFor(x => x.ColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.ColorHex))
            .WithMessage("Color must be a 7-character CSS hex (e.g. #A1B2C3).");
    }
}

public sealed class CreateListHandler : IRequestHandler<CreateListCommand, ListDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public CreateListHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<ListDto> Handle(CreateListCommand request, CancellationToken cancellationToken)
    {
        var list = TodoList.Create(
            _currentUser.Id,
            request.Name.Trim(),
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            string.IsNullOrWhiteSpace(request.ColorHex) ? null : request.ColorHex.Trim().ToUpperInvariant());

        _db.TodoLists.Add(list);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new ListDto(list.Id, list.Name, list.Description, list.ColorHex, list.CreatedAt, list.UpdatedAt);
    }
}
