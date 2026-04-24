using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Violet.Domain.Abstractions;
using Violet.Domain.Common;

namespace Violet.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Stamps <see cref="Entity.CreatedAt"/> and <see cref="Entity.UpdatedAt"/> on
/// every <c>SaveChangesAsync</c>. Added entries get <c>CreatedAt = UpdatedAt
/// = UtcNow</c>; Modified entries get only <c>UpdatedAt = UtcNow</c>. Also
/// assigns <see cref="Entity.Id"/> via the injected <see cref="IGuidGenerator"/>
/// when the aggregate reaches <c>SaveChangesAsync</c> with <c>Id == Guid.Empty</c>,
/// so factories that don't take the generator as an argument still get a
/// UUIDv7 id (ADR-005 identifier strategy).
/// </summary>
public sealed class AuditFieldInterceptor : SaveChangesInterceptor
{
    private readonly IGuidGenerator _guidGenerator;
    private readonly IClock _clock;

    public AuditFieldInterceptor(IGuidGenerator guidGenerator, IClock clock)
    {
        _guidGenerator = guidGenerator;
        _clock = clock;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Stamp(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = _clock.UtcNow;

        foreach (EntityEntry entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is not Entity entity)
            {
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    if (entity.Id == Guid.Empty)
                    {
                        entry.Property(nameof(Entity.Id)).CurrentValue = _guidGenerator.NewId();
                    }
                    entry.Property(nameof(Entity.CreatedAt)).CurrentValue = now;
                    entry.Property(nameof(Entity.UpdatedAt)).CurrentValue = now;
                    break;

                case EntityState.Modified:
                    entry.Property(nameof(Entity.UpdatedAt)).CurrentValue = now;
                    // Never allow CreatedAt to be overwritten post-insert.
                    entry.Property(nameof(Entity.CreatedAt)).IsModified = false;
                    break;
            }
        }
    }
}
