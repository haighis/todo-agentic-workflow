using MediatR;
using Microsoft.EntityFrameworkCore;
using Violet.Application.Abstractions;
using Violet.Application.Exceptions;

namespace Violet.Application.Me;

/// <summary>
/// Returns the authenticated user's profile for <c>GET /api/v1/me</c>.
/// Plan-007 T20.
/// </summary>
public sealed record GetCurrentUserQuery : IRequest<UserProfileDto>;

/// <summary>Wire shape for <c>GET/PATCH /api/v1/me</c>.</summary>
public sealed record UserProfileDto(Guid Id, string Email, string DisplayName, string IanaTimeZone);

public sealed class GetCurrentUserHandler : IRequestHandler<GetCurrentUserQuery, UserProfileDto>
{
    private readonly IVioletDbContext _db;
    private readonly ICurrentUser _currentUser;

    public GetCurrentUserHandler(IVioletDbContext db, ICurrentUser currentUser)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
    }

    public async Task<UserProfileDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var id = _currentUser.Id;
        // User rows aren't filtered by the global query filter (User IS the
        // owner) so no IgnoreQueryFilters is needed.
        var dto = await _db.Users
            .Where(u => u.Id == id)
            .Select(u => new UserProfileDto(u.Id, u.Email, u.DisplayName, u.IanaTimeZone))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (dto is null)
        {
            throw new NotFoundException("User", id);
        }
        return dto;
    }
}
