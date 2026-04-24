using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Violet.Infrastructure.Persistence;

/// <summary>
/// Design-time factory consumed by <c>dotnet ef migrations</c>. Avoids
/// bootstrapping the full web host (and its HTTP-scoped
/// <c>ICurrentUserAccessor</c>) just to read the model. The schema the
/// migration emits must be identical whether or not a user is attached,
/// because the global query filter never affects DDL.
/// </summary>
internal sealed class VioletDbContextDesignTimeFactory : IDesignTimeDbContextFactory<VioletDbContext>
{
    public VioletDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<VioletDbContext>()
            .UseSqlite("Data Source=./violet-design-time.db")
            .Options;
        return new VioletDbContext(options, new NullCurrentUserAccessor());
    }
}
