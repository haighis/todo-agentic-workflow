using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Violet.Application.Abstractions;
using Violet.Domain.Abstractions;
using Violet.Infrastructure.Persistence;
using Violet.Testing;

namespace Violet.Api.Tests.Infrastructure;

/// <summary>
/// Test host for Violet.Api. Swaps the SQLite file backend for an
/// in-memory connection (kept open for the factory's lifetime, so migrations
/// apply to the same database every test shares), swaps <see cref="IClock"/>
/// for <see cref="TestClock"/>, and replaces the impersonation seam with a
/// test-controllable singleton so <see cref="SignInAs"/> can flip the tenant
/// for in-process (non-HTTP) scenarios. Pattern follows ADR-009 §Integration tests.
/// </summary>
/// <remarks>
/// Keeps the production <c>CurrentUserAccessor</c>: HTTP flows (cookie via
/// <c>/__test__/sign-in-cookie</c>; AgentService via bearer + <c>X-Acting-User-Id</c>)
/// resolve the user from <c>HttpContext.User</c> exactly as in production.
/// The test impersonation is consulted only when no <c>HttpContext</c> is
/// active (e.g. driving the DbContext inside a <c>CreateScope()</c> block).
/// </remarks>
public class VioletWebAppFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection;
    private readonly TestImpersonation _testImpersonation = new();

    /// <summary>Exposed so tests can flip the clock forward between acts.</summary>
    public TestClock Clock { get; } = new();

    public VioletWebAppFactory()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
    }

    /// <summary>
    /// Sets (or clears) the ambient test-impersonation user id. Consumed by
    /// <c>CurrentUserAccessor</c> when no HttpContext is active, so in-process
    /// DbContext scopes observe the chosen tenant for query filters and
    /// ownership stamping. HTTP flows ignore this value and read from the
    /// request principal as normal.
    /// </summary>
    public void SignInAs(Guid? userId)
    {
        _testImpersonation.Set(userId);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            // Seed the minimal set of configuration the host needs to boot in
            // test mode. Tests that need different values (e.g. rotation
            // scenarios with both Token and TokenNext) layer on top via
            // WithWebHostBuilder(…).ConfigureAppConfiguration(…).
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AppDb"] = "Data Source=:memory:",
                ["Auth:AgentService:Token"] = "test-token-must-be-at-least-32-chars-long!!",
                ["Otel:Endpoint"] = "http://127.0.0.1:4317",
                // Plan-002 Phase 4 — seed webhook-verifier secrets so the
                // signature-check paths have a real key to HMAC against.
                ["Notifications:Twilio:AccountSid"] = "ACtest",
                ["Notifications:Twilio:AuthToken"] = "test-twilio-auth-token",
                ["Notifications:Twilio:FromNumber"] = "+15550000001",
                ["Notifications:SendGrid:WebhookSigningKey"] = "test-sendgrid-webhook-key",
                ["Notifications:Slack:SigningSecret"] = "test-slack-signing-secret",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Replace the SQLite file-backed DbContext with one bound to the
            // open in-memory connection. The interceptors stay wired via the
            // scope resolver so ownership stamping still runs.
            services.RemoveAll<DbContextOptions<VioletDbContext>>();
            services.AddDbContext<VioletDbContext>((sp, options) =>
            {
                options.UseSqlite(_connection);
                options.AddInterceptors(
                    sp.GetRequiredService<Violet.Infrastructure.Persistence.Interceptors.AuditFieldInterceptor>(),
                    sp.GetRequiredService<Violet.Infrastructure.Persistence.Interceptors.OwnerStampingInterceptor>());
            });

            // Swap the impersonation seam. Keeps the real CurrentUserAccessor,
            // which consults HttpContext.User first and falls through to the
            // impersonation context when no HTTP scope is active.
            services.RemoveAll<IUserImpersonationScope>();
            services.RemoveAll<IUserImpersonationContext>();
            services.AddSingleton<IUserImpersonationScope>(_testImpersonation);
            services.AddSingleton<IUserImpersonationContext>(_testImpersonation);

            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
        });

        builder.ConfigureServices(services =>
        {
            services.AddHostedService<MigrateOnStartupService>();
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _connection.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class MigrateOnStartupService : IHostedService
    {
        private readonly IServiceProvider _provider;
        public MigrateOnStartupService(IServiceProvider provider) => _provider = provider;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            using var scope = _provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
            db.Database.Migrate();
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    /// <summary>
    /// Test-controlled impersonation seam. Implements both the writer and
    /// reader halves so the real <c>CurrentUserAccessor</c> resolves to the
    /// mutable <see cref="Set"/> value when no HttpContext is on the stack.
    /// Singleton-scoped, threadsafe via a volatile read.
    /// </summary>
    private sealed class TestImpersonation : IUserImpersonationScope, IUserImpersonationContext
    {
        private Guid? _userId;

        public Guid? CurrentOwnerId => _userId;

        public void Set(Guid? userId) => _userId = userId;

        public IDisposable Impersonate(Guid ownerId)
        {
            if (ownerId == Guid.Empty)
            {
                throw new ArgumentException("Owner id must not be Guid.Empty.", nameof(ownerId));
            }
            var previous = _userId;
            _userId = ownerId;
            return new Restorer(this, previous);
        }

        private sealed class Restorer : IDisposable
        {
            private readonly TestImpersonation _owner;
            private readonly Guid? _previous;
            private bool _disposed;

            public Restorer(TestImpersonation owner, Guid? previous)
            {
                _owner = owner;
                _previous = previous;
            }

            public void Dispose()
            {
                if (_disposed) { return; }
                _disposed = true;
                _owner._userId = _previous;
            }
        }
    }
}
