using Violet.Domain.Abstractions;

namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Sprint-1 placeholder implementation of <see cref="ICurrentUserAccessor"/>.
/// Always returns <c>null</c>; combined with the global query filter this
/// hides every user-scoped row by default until ADR-006 wires in the real
/// <c>HttpContext.User</c>-backed accessor. Registered in
/// <see cref="DependencyInjection"/> with a <c>TryAddScoped</c> so plan-006
/// can replace it without a code change here.
/// </summary>
internal sealed class NullCurrentUserAccessor : ICurrentUserAccessor
{
    public Guid? UserId => null;
}
