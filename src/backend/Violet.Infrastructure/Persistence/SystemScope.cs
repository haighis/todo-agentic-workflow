using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;

namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Infrastructure helper for future plan-002 Hangfire maintenance jobs and the
/// migrator's seed path (plan-006 T23). Creates an <see cref="IServiceScope"/>
/// that produces a <see cref="VioletDbContext"/> wired to the system principal
/// — no <see cref="ICurrentUser"/> / <see cref="ICurrentUserAccessor"/> is
/// required, because the returned context is meant to be used with
/// <see cref="EntityFrameworkQueryableExtensions.IgnoreQueryFilters{TEntity}"/>
/// at the specific DbSet being queried. Callers must be listed in
/// <see cref="IgnoreQueryFiltersWhitelist"/>.
/// </summary>
/// <remarks>
/// The helper deliberately does <em>not</em> call <c>IgnoreQueryFilters</c>
/// itself — per-query discipline keeps each bypass reviewable and lets the
/// whitelist test attribute each bypass to a specific method. No production
/// callers exist in Sprint 2; this scaffold unblocks plan-002 without
/// requiring a cross-plan refactor.
/// </remarks>
public static class SystemScope
{
    /// <summary>
    /// Creates an <see cref="IServiceScope"/> backed by <paramref name="rootProvider"/>.
    /// The caller owns the scope and must dispose it (<c>using var scope = ...</c>);
    /// pulling a <see cref="VioletDbContext"/> out of the scope's provider gives
    /// you a context whose <see cref="ICurrentUserAccessor.UserId"/> is
    /// whatever the root provider resolves (typically <c>null</c>, because
    /// background hosts register the <c>NullCurrentUserAccessor</c>
    /// placeholder). Couple with <c>dbSet.IgnoreQueryFilters()</c> at the
    /// specific query site.
    /// </summary>
    public static IServiceScope CreateSystemScope(IServiceProvider rootProvider)
    {
        if (rootProvider is null)
        {
            throw new ArgumentNullException(nameof(rootProvider));
        }
        return rootProvider.CreateScope();
    }
}
