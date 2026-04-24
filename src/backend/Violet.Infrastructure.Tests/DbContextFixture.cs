using Microsoft.EntityFrameworkCore;
using Violet.Domain.Abstractions;
using Violet.Infrastructure.Persistence;
using Violet.Infrastructure.Persistence.Identity;
using Violet.Infrastructure.Persistence.Interceptors;

namespace Violet.Infrastructure.Tests;

/// <summary>
/// Spins up a fresh SQLite file database per test class and applies the EF
/// Core migrations so tests read the real schema (indexes, FKs, constraints),
/// not a model-only <c>EnsureCreated</c> approximation.
/// </summary>
public sealed class DbContextFixture : IDisposable
{
    private readonly string _dbPath;

    /// <summary>Accessor whose <c>UserId</c> tests mutate directly between queries.</summary>
    public MutableCurrentUserAccessor CurrentUser { get; } = new();

    public IGuidGenerator GuidGenerator { get; } = new UuidV7Generator();

    /// <summary>
    /// Test-controllable clock. Exposed as a concrete <see cref="Violet.Testing.TestClock"/>
    /// so individual tests can set or advance the ambient "now" and assert exact
    /// audit timestamps.
    /// </summary>
    public Violet.Testing.TestClock Clock { get; } = new();

    public string ConnectionString { get; }

    public DbContextFixture()
    {
        _dbPath = Path.Combine(
            Path.GetTempPath(),
            $"violet-tests-{Guid.NewGuid():N}.db");
        ConnectionString = $"Data Source={_dbPath}";

        using var ctx = CreateContext();
        ctx.Database.Migrate();
    }

    public VioletDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<VioletDbContext>()
            .UseSqlite(ConnectionString)
            .AddInterceptors(new AuditFieldInterceptor(GuidGenerator, Clock))
            .Options;
        return new VioletDbContext(options, CurrentUser);
    }

    /// <summary>
    /// Context variant with no audit interceptor — used by tests that need to
    /// assert interceptor behavior in isolation or plant rows with fixed ids.
    /// </summary>
    public VioletDbContext CreateContextWithoutInterceptor()
    {
        var options = new DbContextOptionsBuilder<VioletDbContext>()
            .UseSqlite(ConnectionString)
            .Options;
        return new VioletDbContext(options, CurrentUser);
    }

    public void Dispose()
    {
        try
        {
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
            // Leave orphans for the temp dir sweep; failing Dispose would mask test failures.
        }
    }
}

/// <summary>Trivial mutable accessor so tests can flip the current user.</summary>
public sealed class MutableCurrentUserAccessor : ICurrentUserAccessor
{
    public Guid? UserId { get; set; }
}
