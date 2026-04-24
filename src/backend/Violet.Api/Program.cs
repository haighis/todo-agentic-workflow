using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Hangfire;
using Hangfire.InMemory;
using Hangfire.Storage.SQLite;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Prometheus;
using Serilog;
using Violet.Api.Auth;
using Violet.Api.Auth.Options;
using Violet.Api.Endpoints;
using Violet.Api.Idempotency;
using Violet.Api.Middleware;
using Violet.Api.OpenApi;
using Violet.Application;
using Violet.Application.Abstractions;
using Violet.Application.Auth;
using Violet.Application.Behaviors;
using Violet.Domain.Abstractions;
using Violet.Infrastructure;
using Violet.Infrastructure.Auth;
using Violet.Infrastructure.Notifications;
using Violet.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// Base appsettings ship with /data/violet.db for container deployments.
// Plain `dotnet run` without ASPNETCORE_ENVIRONMENT=Development keeps that
// path — on Windows `\data` usually does not exist and Hangfire fails opening
// the SQLite file. Map AppDb next to this project when the volume directory
// is absent (Development appsettings already override this when env is set).
ApplyLocalAppDbWhenDataVolumeMissing(builder);

// Map the operator-friendly env vars onto the Options-bound section so
// deployments can set AGENT_SERVICE_TOKEN / AGENT_SERVICE_TOKEN_NEXT directly
// (rather than the double-underscore form). Configuration later-last wins.
{
    var overrides = new Dictionary<string, string?>();
    var primary = Environment.GetEnvironmentVariable("AGENT_SERVICE_TOKEN");
    if (!string.IsNullOrWhiteSpace(primary))
    {
        overrides[$"{AgentServiceOptions.SectionName}:Token"] = primary;
    }
    var next = Environment.GetEnvironmentVariable("AGENT_SERVICE_TOKEN_NEXT");
    if (!string.IsNullOrWhiteSpace(next))
    {
        overrides[$"{AgentServiceOptions.SectionName}:TokenNext"] = next;
    }
    var authEnabled = Environment.GetEnvironmentVariable("AUTH_ENABLED");
    if (!string.IsNullOrWhiteSpace(authEnabled))
    {
        overrides["Auth:Enabled"] = authEnabled;
    }
    var devUserId = Environment.GetEnvironmentVariable("AUTH_DEVELOPMENT_USER_ID");
    if (!string.IsNullOrWhiteSpace(devUserId))
    {
        overrides["Auth:DevelopmentUserId"] = devUserId;
    }
    if (overrides.Count > 0)
    {
        builder.Configuration.AddInMemoryCollection(overrides);
    }
}

// ---------------------------------------------------------------------------
// Logging — Serilog JSON sink on stdout, configured from appsettings.
// ---------------------------------------------------------------------------
builder.Host.UseSerilog((ctx, services, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(new Serilog.Formatting.Compact.CompactJsonFormatter()));

// ---------------------------------------------------------------------------
// MediatR + FluentValidation (scan the Application assembly). Pipeline
// behaviours (plan-007 T3/T4) run in order: validation → logging → metrics.
// ---------------------------------------------------------------------------
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblyContaining<IApplicationMarker>();
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(MetricsBehavior<,>));
});
builder.Services.AddValidatorsFromAssemblyContaining<IApplicationMarker>();

// Minimal API JSON: OpenRouter tool calls send string enums (e.g. priority "None").
// Without this, POST bodies fail model binding with 400 while Serilog may only show a terse line.
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Memory cache + idempotency store (plan-007 T13).
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();

// ProblemDetails with traceId customization (plan-007 T9) + the exception
// handler that maps typed exceptions to RFC 7807 bodies (plan-007 T8).
builder.Services.AddVioletProblemDetails();
builder.Services.AddExceptionHandler<ExceptionToProblemDetailsHandler>();

// ---------------------------------------------------------------------------
// Infrastructure (EF Core / SQLite) — ADR-005 persistence.
// ---------------------------------------------------------------------------
var appDbConnectionString = builder.Configuration.GetConnectionString("AppDb")
    ?? throw new InvalidOperationException(
        "Missing connection string 'AppDb'. Set ConnectionStrings:AppDb in configuration.");
builder.Services.AddVioletPersistence(appDbConnectionString);

// ---------------------------------------------------------------------------
// Authentication & multi-tenancy (ADR-006, plan-006 Phases 1-3).
// ---------------------------------------------------------------------------

// Options: bind + validate on startup. Validation is gated so dev/test hosts
// boot cleanly with empty placeholders (the first real login call will still
// surface a clear error from the OAuth middleware). Production (anything
// not Development or Test) enforces the DataAnnotations.
var enforceAuthValidation = !builder.Environment.IsDevelopment()
    && !builder.Environment.IsEnvironment("Test");
var auth0OptionsBuilder = builder.Services.AddOptions<Auth0OAuthOptions>()
    .Bind(builder.Configuration.GetSection(Auth0OAuthOptions.SectionName));
builder.Services.AddOptions<CookieAuthOptions>()
    .Bind(builder.Configuration.GetSection(CookieAuthOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
// Agent sidecar — data-annotations-validated in every environment; the
// Development appsettings ship with a dev-only sentinel so the API boots
// without needing real creds in a fresh clone.
builder.Services.AddOptions<AgentServiceOptions>()
    .Bind(builder.Configuration.GetSection(AgentServiceOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
if (enforceAuthValidation)
{
    auth0OptionsBuilder.ValidateDataAnnotations().ValidateOnStart();
}

builder.Services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
builder.Services.AddSingleton<IPostConfigureOptions<AuthOptions>, AuthOptionsDevelopmentDefaults>();
builder.Services.AddOptions<AuthOptions>()
    .Bind(builder.Configuration.GetSection(AuthOptions.SectionName))
    .ValidateOnStart();

// ICurrentUser / ICurrentUserAccessor / impersonation / system context.
// CurrentUserAccessor implements both I*s; register once and alias.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<UserImpersonationScope>();
builder.Services.AddSingleton<IUserImpersonationScope>(sp =>
    sp.GetRequiredService<UserImpersonationScope>());
builder.Services.AddSingleton<IUserImpersonationContext>(sp =>
    sp.GetRequiredService<UserImpersonationScope>());
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<ICurrentUser>(sp =>
    sp.GetRequiredService<CurrentUserAccessor>());
// Replace the Sprint-1 NullCurrentUserAccessor placeholder (registered via
// TryAddScoped in AddVioletPersistence) with the real implementation.
builder.Services.Replace(ServiceDescriptor.Scoped<ICurrentUserAccessor>(sp =>
    sp.GetRequiredService<CurrentUserAccessor>()));
builder.Services.AddSingleton<ISystemContext, SystemContext>();

// Provisioning seam — resolver lives in Infrastructure; Application owns the contract.
builder.Services.AddScoped<IExternalIdentityResolver, ExternalIdentityResolver>();

// Data protection — persist keys only when we have a mounted volume.
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Test"))
{
    var cookieOptions = builder.Configuration
        .GetSection(CookieAuthOptions.SectionName)
        .Get<CookieAuthOptions>() ?? new CookieAuthOptions();
    var keyPath = cookieOptions.DataProtectionKeyPath;
    if (!string.IsNullOrWhiteSpace(keyPath))
    {
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keyPath))
            .SetApplicationName("violet-api");
    }
}

// Authentication pipeline: Cookie default + Auth0 OIDC (Google via Auth0 Universal Login).
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        // TODO(plan-006 Phase 5): move to Events.OnValidatePrincipal for true
        // idle-timeout enforcement. Sprint 2 uses SlidingExpiration across
        // the full ExpireTimeSpan — it refreshes the cookie on every request
        // but doesn't force re-auth on inactivity.
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // http://localhost and http://127.0.0.1 over plain HTTP cannot store
        // Secure cookies in strict browsers. Test, Development, and local
        // same-origin (Vite :5173 → Kestrel :5080) use SameAsRequest; prod uses Always.
        options.Cookie.SecurePolicy =
            builder.Environment.IsEnvironment("Test")
            || builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.LoginPath = "/auth/login";
        options.AccessDeniedPath = "/auth/login";

        // API-style paths (/api/*, /internal/*, /auth/logout, /auth/me,
        // /auth/complete-profile) must return 401/403 for programmatic clients
        // instead of the default 302 redirect to the login page. Browser
        // navigation paths keep the redirect behavior for the classic UX.
        static bool IsApiPath(PathString path) =>
            path.StartsWithSegments("/api")
            || path.StartsWithSegments("/internal")
            || path.StartsWithSegments("/auth/logout")
            || path.StartsWithSegments("/auth/me")
            || path.StartsWithSegments("/auth/complete-profile");

        options.Events.OnRedirectToLogin = ctx =>
        {
            if (IsApiPath(ctx.Request.Path))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = ctx =>
        {
            if (IsApiPath(ctx.Request.Path))
            {
                ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    })
    .AddOpenIdConnect("Auth0", "Auth0", options =>
    {
        var auth0Options = builder.Configuration
            .GetSection(Auth0OAuthOptions.SectionName)
            .Get<Auth0OAuthOptions>() ?? new Auth0OAuthOptions();
        var domain = string.IsNullOrWhiteSpace(auth0Options.Domain)
            ? "violet-dev-placeholder.us.auth0.com" : auth0Options.Domain.Trim().TrimEnd('/');
        options.Authority = $"https://{domain}/";
        options.ClientId = string.IsNullOrWhiteSpace(auth0Options.ClientId)
            ? "violet-dev-placeholder-auth0-id" : auth0Options.ClientId;
        options.ClientSecret = string.IsNullOrWhiteSpace(auth0Options.ClientSecret)
            ? "violet-dev-placeholder-auth0-secret" : auth0Options.ClientSecret;
        options.CallbackPath = "/signin-auth0";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.SaveTokens = false;
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.ClaimActions.MapJsonKey(ClaimTypes.Email, "email");
        options.ClaimActions.MapJsonKey(ClaimTypes.Name, "name");
        options.Events.OnTicketReceived = OnOAuthTicketReceivedAsync;
    })
    .AddScheme<AuthenticationSchemeOptions, AgentServiceAuthenticationHandler>(
        AgentServiceAuthenticationHandler.SchemeName, _ => { });

builder.Services.AddAuthorization(options =>
{
    // Cookie is the default challenge scheme; the fallback policy requires any
    // authenticated user, which — combined with SchemeScopeMiddleware — means
    // cookie principals can reach /auth and /api/v1 while AgentService
    // principals own /internal. Unauthenticated requests get the cookie
    // sign-in redirect unless they targeted /internal, where the middleware
    // upgrades the challenge to the AgentService scheme.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy("RequireUser", p => p.RequireAuthenticatedUser());

    // Reserved for future maintenance endpoints (plan-002 Hangfire etc.).
    // No v1 routes use it; the claim is emitted nowhere in Sprint 2, so
    // nothing satisfies it — that is intentional.
    options.AddPolicy("RequireSystem", p => p.RequireClaim("system", "true"));

    options.AddPolicy("RequireAgentService", p => p
        .AddAuthenticationSchemes(AgentServiceAuthenticationHandler.SchemeName)
        .RequireAuthenticatedUser()
        .RequireClaim(AgentServiceAuthenticationHandler.AgentServiceClaimType, "true"));

    options.AddPolicy("RequireOwner", p => p.AddRequirements(new OwnerRequirement()));
});
builder.Services.AddScoped<IAuthorizationHandler, OwnerAuthorizationHandler>();
builder.Services.AddScoped<OwnerLookup>();
builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "RequestVerificationToken";
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = builder.Environment.IsEnvironment("Test") || builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

// ---------------------------------------------------------------------------
// Rate limiting (plan-007 T12). Two named policies:
//   - "api-global": 100 req/min sliding-window keyed on authenticated user id.
//   - "internal-sidecar": 200 req/min sliding-window keyed on X-Acting-User-Id.
// 429 responses carry Retry-After and flow through ProblemDetails.
// ---------------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)retry.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await context.HttpContext.Response.WriteAsync(
            "{\"type\":\"" + ProblemTypes.TooManyRequests + "\",\"title\":\"Too Many Requests\",\"status\":429}",
            cancellationToken).ConfigureAwait(false);
    };

    options.AddPolicy(EndpointGroupExtensions.ApiGlobalRateLimitPolicy, http =>
    {
        var key = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "anonymous";
        return RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    });

    options.AddPolicy(EndpointGroupExtensions.InternalSidecarRateLimitPolicy, http =>
    {
        var key = http.Request.Headers[AgentServiceAuthenticationHandler.ActingUserHeader].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            key = "no-acting-user";
        }
        return RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 200,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    });

    // Plan-002 T26 — webhook-global policy: 60 req/min per remote IP. Keyed
    // on the connection's remote address so a single misbehaving provider
    // (or attacker) can't saturate the surface for every other caller.
    options.AddPolicy(Violet.Api.Endpoints.NotificationWebhookEndpoints.WebhookRateLimitPolicy, http =>
    {
        var key = http.Connection.RemoteIpAddress?.ToString()
            ?? http.Request.Headers["X-Forwarded-For"].FirstOrDefault()
            ?? "anonymous";
        return RateLimitPartition.GetSlidingWindowLimiter(key, _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            AutoReplenishment = true,
        });
    });
});

// CORS — SPA with credentials. Cors:SpaOrigin may be a comma-separated list
// (e.g. http://localhost:5173,http://app.violet.local) for Vite + Traefik flows.
var spaOrigins =
    (builder.Configuration["Cors:SpaOrigin"] ?? "http://app.violet.local")
        .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Where(static o => !string.IsNullOrWhiteSpace(o))
        .DefaultIfEmpty("http://app.violet.local")
        .ToArray();
builder.Services.AddCors(options =>
{
    options.AddPolicy("SpaWithCredentials", policy =>
    {
        policy.WithOrigins(spaOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .SetPreflightMaxAge(TimeSpan.FromHours(1));
    });
});

// ---------------------------------------------------------------------------
// Hangfire — same SQLite store as the app, distinct file suffix to keep the
// job DB separable at ops time. Skipped under the Test environment: the
// WebApplicationFactory host uses an in-memory connection and the hangfire
// path ("./violet-hangfire.db") would otherwise try to create a file next to
// the test output directory and collide between parallel test runs. The
// integration tests don't exercise Hangfire.
// ---------------------------------------------------------------------------
if (!builder.Environment.IsEnvironment("Test"))
{
    builder.Services.AddHangfire(cfg => cfg
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSQLiteStorage(SqliteConnectionStringToFilePath(appDbConnectionString)));
    builder.Services.AddHangfireServer();
}
else
{
    // Test env — Hangfire still needs JobStorage / IBackgroundJobClient /
    // IRecurringJobManager to be resolvable by the notification scheduler,
    // but no background server runs (the integration tests assert that the
    // ScheduledJob row is created and that the BJC was called; Hangfire's
    // worker pool is irrelevant). The in-memory storage stays per-process.
    builder.Services.AddHangfire(cfg => cfg
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseInMemoryStorage());
}

// Notification stack — channel dispatchers + scheduler + recurring jobs.
// Plan-002 Phases 1-3.
builder.Services.AddVioletNotifications(builder.Configuration, builder.Environment);

// ---------------------------------------------------------------------------
// OpenTelemetry — traces + metrics, OTLP to the collector.
//
// Endpoint resolution precedence (highest first):
//   1. OTEL_EXPORTER_OTLP_ENDPOINT — standard OTel SDK env var, wins in all
//      deployed environments where an override is wired.
//   2. Otel:Endpoint in configuration (appsettings / user-secrets).
//   3. http://otel-collector:4317 — default for the local docker-compose
//      topology. The OTLP SDK auto-reads OTEL_EXPORTER_OTLP_ENDPOINT too,
//      but we resolve it here explicitly so the effective value can be
//      logged and so a null/empty Otel:Endpoint in config cannot mask it.
// ---------------------------------------------------------------------------
const string serviceName = "violet-api";
var otlpEndpoint =
    Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT")
    ?? builder.Configuration["Otel:Endpoint"]
    ?? "http://otel-collector:4317";
if (string.IsNullOrWhiteSpace(otlpEndpoint))
{
    otlpEndpoint = "http://otel-collector:4317";
}

builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(serviceName))
    .WithTracing(t => t
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddEntityFrameworkCoreInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint)))
    .WithMetrics(m => m
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddRuntimeInstrumentation()
        .AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint)));

// ---------------------------------------------------------------------------
// Health checks (liveness + readiness with DbContext check).
// ---------------------------------------------------------------------------
builder.Services
    .AddHealthChecks()
    .AddDbContextCheck<VioletDbContext>("db", tags: new[] { "ready" });

// ---------------------------------------------------------------------------
// Swagger / API surface (plan-007 T16).
// ---------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Violet API",
        Version = "v1",
        Description = "HTTP surface for the Violet backend. Public endpoints "
            + "sit under /api/v1; /internal/* is private to the agent sidecar.",
    });
    // Cookie auth is the default scheme; describe it so the generated
    // TypeScript client knows credentials must be included.
    options.AddSecurityDefinition("Cookie", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        In = Microsoft.OpenApi.Models.ParameterLocation.Cookie,
        Name = ".AspNetCore.Cookies",
        Description = "Session cookie set by /auth/login/{provider}.",
    });
    options.SchemaFilter<PagedResultSchemaFilter>();
    options.SchemaFilter<ProblemDetailsTraceIdSchemaFilter>();
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// Migrations policy per ADR-005: non-prod auto-migrates on startup; in
// production the API container does NOT auto-migrate — CI/CD runs
// `dotnet ef database update` out-of-band. See the persistence README.
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Test"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<VioletDbContext>();
    await db.Database.MigrateAsync();
    if (app.Environment.IsDevelopment())
    {
        var authOpts = scope.ServiceProvider.GetRequiredService<IOptions<AuthOptions>>().Value;
        if (!authOpts.Enabled && authOpts.DevelopmentUserId is { } devId)
        {
            await DevelopmentAuthUserSeed.EnsureUserAsync(db, devId, default);
        }
    }
}

// Recurring jobs — register against Hangfire. Skipped under the Test
// environment where Hangfire itself is not registered.
if (!app.Environment.IsEnvironment("Test"))
{
    using var scope = app.Services.CreateScope();
    var manager = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    NotificationRecurringJobs.RegisterAll(manager);

    // Plan-002 T35 — Hangfire dashboard at /admin/hangfire, gated by the
    // dashboard auth filter (allow-all in Development; require the system
    // claim everywhere else). Not mounted under Test because Hangfire itself
    // is disabled there.
    app.UseHangfireDashboard("/admin/hangfire", new DashboardOptions
    {
        Authorization = new[] { new Violet.Api.Hangfire.HangfireDashboardAuthFilter(app.Environment) },
    });
}

// Exception handler — translates typed exceptions into RFC 7807 bodies.
// Plan-007 T8. Must run before the rest of the pipeline so every downstream
// failure routes through it.
app.UseExceptionHandler();

app.UseSerilogRequestLogging();

app.UseSwagger();
app.UseSwaggerUI(c => c.RoutePrefix = "swagger");

app.UseRouting();

// Correlation id — W3C traceparent ingest + Serilog LogContext enrichment.
// Plan-007 T5. Registered immediately after routing so every downstream
// middleware (auth, exception handler, rate limiter) sees the value.
app.UseMiddleware<CorrelationIdMiddleware>();

// CORS before auth — credentialed preflight must include the cookie.
app.UseCors("SpaWithCredentials");
app.UseAuthentication();
// Local dev: optional auth bypass (Auth:Enabled=false) after the auth stack runs.
app.UseMiddleware<DevelopmentAuthenticationMiddleware>();
// Path-scheme enforcement — cookie only on /api/v1+/auth, AgentService only on
// /internal. ADR-006 §Endpoint split; plan-006 T36.
app.UseMiddleware<SchemeScopeMiddleware>();
app.UseAuthorization();

// Rate limiting (plan-007 T12). Named policies are opted-in per endpoint
// group by the EndpointGroupExtensions helpers.
app.UseRateLimiter();

// Prometheus HTTP instrumentation (captures per-endpoint metrics) + scrape endpoint.
app.UseHttpMetrics();

// Liveness: process is up. No dependency checks.
app.MapHealthChecks("/healthz", new HealthCheckOptions
{
    Predicate = _ => false,
    ResponseWriter = HealthCheckResponseWriter.WriteMinimal,
}).AllowAnonymous();

// Readiness: dependencies (DbContext) reachable.
app.MapHealthChecks("/readyz", new HealthCheckOptions
{
    Predicate = r => r.Tags.Contains("ready"),
    ResponseWriter = HealthCheckResponseWriter.WriteMinimal,
}).AllowAnonymous();

app.MapMetrics("/metrics");

app.MapGet("/ping", () => Results.Ok(new { pong = true })).AllowAnonymous();

// Aggregator (plan-007 T1) — chains every endpoint-group extension. Sprint 3
// registers Operational + Auth + Internal; Phase 4–6 aggregates plug into
// the same composition when their agents land.
app.MapEndpoints();

// Test-only backdoor sign-in — enabled exclusively under the "Test"
// environment so integration tests can plant a cookie without emulating the
// full OAuth round trip. ADR-009 permits it as long as it is compiled out of
// production; we gate on the env var instead of `#if DEBUG` because Debug is
// used in local dev where we don't want an exposed backdoor.
if (app.Environment.IsEnvironment("Test"))
{
    app.MapPost("/__test__/sign-in-cookie", async (HttpContext http, Guid userId) =>
    {
        var identity = new ClaimsIdentity(CookieAuthenticationDefaults.AuthenticationScheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        identity.AddClaim(new Claim(CurrentUserAccessor.IanaTimeZoneClaimType, "UTC"));
        var principal = new ClaimsPrincipal(identity);
        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        return Results.NoContent();
    }).AllowAnonymous();
}

app.Run();

// ---------------------------------------------------------------------------
// OIDC / OAuth callback helper — runs on the post-callback ticket, invokes
// the resolver, and replaces the principal's claim set with the canonical
// { NameIdentifier, Email, iana_tz } triple.
// ---------------------------------------------------------------------------
static async Task OnOAuthTicketReceivedAsync(TicketReceivedContext context)
{
    var http = context.HttpContext;
    var services = http.RequestServices;
    var resolver = services.GetRequiredService<IExternalIdentityResolver>();
    var db = services.GetRequiredService<VioletDbContext>();

    var incoming = context.Principal ?? throw new InvalidOperationException("Missing principal.");
    var scheme = context.Scheme.Name;
    var providerKey = scheme.ToLowerInvariant();
    var providerUserId = incoming.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException($"Provider '{scheme}' returned no NameIdentifier claim.");
    var email = incoming.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
    // Auth0 + upstream IdP: treat a non-empty email claim as usable for linking.
    var emailVerified = !string.IsNullOrWhiteSpace(email);
    var displayName = incoming.FindFirstValue(ClaimTypes.Name) ?? email;
    var tz = incoming.FindFirstValue(CurrentUserAccessor.IanaTimeZoneClaimType) ?? string.Empty;

    var descriptor = new ExternalIdentityDescriptor(
        Provider: providerKey,
        ProviderUserId: providerUserId,
        Email: email,
        EmailVerified: emailVerified,
        DisplayName: displayName,
        IanaTimeZone: tz);

    var user = await resolver.ResolveOrCreateAsync(descriptor, http.RequestAborted).ConfigureAwait(false);
    await db.SaveChangesAsync(http.RequestAborted).ConfigureAwait(false);

    // Replace the principal with the canonical claim set.
    var identity = new ClaimsIdentity(
        authenticationType: CookieAuthenticationDefaults.AuthenticationScheme,
        nameType: ClaimTypes.Name,
        roleType: ClaimTypes.Role);
    identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
    if (!string.IsNullOrEmpty(user.Email))
    {
        identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
    }
    identity.AddClaim(new Claim(CurrentUserAccessor.IanaTimeZoneClaimType, user.IanaTimeZone ?? string.Empty));
    if (!string.IsNullOrWhiteSpace(user.DisplayName))
    {
        identity.AddClaim(new Claim(ClaimTypes.Name, user.DisplayName));
    }
    context.Principal = new ClaimsPrincipal(identity);

    if (string.IsNullOrWhiteSpace(user.IanaTimeZone))
    {
        context.Properties!.SetString(AuthEndpoints.NeedsTimeZoneCaptureProperty, "1");
        // Nudge the user through profile completion before landing on their
        // originally requested URL.
        context.Properties.RedirectUri = "/auth/complete-profile?returnUrl="
            + Uri.EscapeDataString(context.Properties.RedirectUri ?? "/");
    }
}

/// <summary>
/// If <c>AppDb</c> points at the default Linux mount <c>/data/*.db</c> but that
/// directory does not exist, use <c>violet.db</c> under the project content root
/// so local runs and CI can create the file.
/// </summary>
static void ApplyLocalAppDbWhenDataVolumeMissing(WebApplicationBuilder builder)
{
    var cs = builder.Configuration.GetConnectionString("AppDb");
    if (string.IsNullOrWhiteSpace(cs))
    {
        return;
    }

    var dataSource = TryGetSqliteDataSourcePath(cs);
    if (string.IsNullOrWhiteSpace(dataSource))
    {
        return;
    }

    var normalized = dataSource.Trim();
    var isDefaultDataMount = normalized.StartsWith("/data/", StringComparison.Ordinal)
        || string.Equals(normalized, "/data", StringComparison.Ordinal);
    if (!isDefaultDataMount)
    {
        return;
    }

    string dir;
    try
    {
        dir = Path.GetDirectoryName(Path.GetFullPath(normalized))
            ?? string.Empty;
    }
    catch (Exception)
    {
        return;
    }

    if (Directory.Exists(dir))
    {
        return;
    }

    var localDb = Path.Combine(builder.Environment.ContentRootPath, "violet.db");
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["ConnectionStrings:AppDb"] = $"Data Source={localDb}",
    });
}

static string? TryGetSqliteDataSourcePath(string connectionString)
{
    const string prefix = "Data Source=";
    var part = connectionString
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .FirstOrDefault(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    return part is null ? null : part[prefix.Length..].Trim();
}

// Translate a SQLite connection string (e.g. `Data Source=./violet.db`) into
// the raw file path Hangfire.Storage.SQLite expects.
static string SqliteConnectionStringToFilePath(string connectionString)
{
    var path = TryGetSqliteDataSourcePath(connectionString);
    if (string.IsNullOrWhiteSpace(path))
    {
        return "./violet-hangfire.db";
    }

    // Side-by-side with the app DB, e.g. ./violet.db -> ./violet-hangfire.db
    var dir = Path.GetDirectoryName(path);
    var file = Path.GetFileNameWithoutExtension(path) + "-hangfire" + Path.GetExtension(path);
    return string.IsNullOrEmpty(dir) ? file : Path.Combine(dir, file);
}

// Make Program discoverable to WebApplicationFactory<Program> in the test project.
public partial class Program
{
}

internal static class HealthCheckResponseWriter
{
    public static Task WriteMinimal(HttpContext context, Microsoft.Extensions.Diagnostics.HealthChecks.HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var payload = $"{{\"status\":\"{report.Status}\"}}";
        return context.Response.WriteAsync(payload);
    }
}
