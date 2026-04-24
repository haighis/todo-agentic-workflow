using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Infrastructure.Persistence;
using Violet.Infrastructure.Persistence.Identity;
using Violet.Infrastructure.Persistence.Interceptors;

namespace Violet.Infrastructure;

/// <summary>
/// Composition root for the Infrastructure layer. The API project calls
/// <see cref="AddVioletPersistence"/> once during startup; no other
/// assembly should reference the concrete types registered here.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Registers the SQLite-backed <see cref="VioletDbContext"/>, the UUIDv7
    /// identifier generator, the audit-stamping save-changes interceptor, and
    /// the placeholder <see cref="ICurrentUserAccessor"/>. Plan-006 replaces
    /// the null accessor with an <c>HttpContext.User</c>-backed one using
    /// <c>TryAddScoped</c>, so registering the placeholder here with
    /// <c>TryAddScoped</c> lets plan-006 override it without touching this
    /// method.
    /// </summary>
    public static IServiceCollection AddVioletPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "Connection string is required.", nameof(connectionString));
        }

        services.AddSingleton<IGuidGenerator, UuidV7Generator>();
        services.TryAddSingleton<IClock, SystemClock>();
        services.AddSingleton<AuditFieldInterceptor>();
        // OwnerStampingInterceptor depends on the scoped ICurrentUser; the
        // interceptor itself is therefore scoped and resolved per DbContext.
        services.AddScoped<OwnerStampingInterceptor>();
        services.TryAddScoped<ICurrentUserAccessor, NullCurrentUserAccessor>();

        services.AddDbContext<VioletDbContext>((sp, options) =>
        {
            options.UseSqlite(connectionString);
            options.AddInterceptors(
                sp.GetRequiredService<AuditFieldInterceptor>(),
                sp.GetRequiredService<OwnerStampingInterceptor>());
        });

        // Expose the concrete context through the Application abstraction so
        // MediatR handlers can depend on IVioletDbContext without a reference
        // to the Infrastructure project.
        services.AddScoped<IVioletDbContext>(sp => sp.GetRequiredService<VioletDbContext>());

        return services;
    }
}
