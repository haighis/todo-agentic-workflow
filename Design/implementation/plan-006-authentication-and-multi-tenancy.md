# Implementation Plan — ADR-006: Authentication & Multi-tenancy

**ADR:** [adr-006-authentication-and-multi-tenancy.md](../adr-006-authentication-and-multi-tenancy.md)
**Depends on plans for:** ADR-003 (Architecture Overview — solution layout, DI composition root), ADR-005 (Data Model — `User`, `ExternalIdentity`, `OwnerId` column on every user-scoped aggregate)
**Feeds into plans for:** ADR-007 (Backend API — every business endpoint consumes `RequireUser`/`RequireOwner` and the 401/403 status mapping), ADR-008 (Frontend Components — login UI invokes `/auth/login/{provider}` and depends on the cookie session), ADR-001 (Conversational Agent — tool layer executes as `ICurrentUser`), ADR-002 (Notifications & Scheduling — background jobs use `ISystemContext` + scoped impersonation)

## Scope recap

Stand up **Auth0 OIDC** sign-in against an ASP.NET Core 8 API (Google is offered **only** as a social connection in the Auth0 tenant — no parallel native OAuth handlers on the API), issue an HTTP-only cookie session, provision `User` + `ExternalIdentity` records on first login (with account linking by verified email), expose a scoped `ICurrentUser` service populated from `HttpContext.User`, and enforce strict per-user isolation via three independent layers — EF Core global query filter on `OwnerId`, `SaveChangesAsync` ownership stamping/validation, and `RequireUser` / `RequireOwner` authorization policies — with an enumerated `IgnoreQueryFilters` whitelist guarded by a static check.

## Deliverables

- `Auth0OAuthOptions`, `CookieAuthOptions` bound from configuration with env-var secret sources.
- `AddAuthentication().AddCookie().AddOpenIdConnect("Auth0", …)` wired in `Program.cs` with callback path `/signin-auth0`.
- `/auth/login/Auth0`, `/signin-auth0`, `/auth/logout` endpoints with same-origin `returnUrl` validation.
- `ExternalIdentityResolver` implementing the resolve-or-link-or-create provisioning flow against `User` + `ExternalIdentity`.
- `ICurrentUser` contract + `CurrentUserAccessor` scoped implementation reading claims from `HttpContext.User`.
- `ISystemContext` + `IUserImpersonationScope` for background/job code paths.
- `AppDbContext` global query filter on every aggregate carrying `OwnerId`, plus `SaveChangesAsync` override that stamps/validates `OwnerId` on insert.
- `RequireUser`, `RequireOwner`, `RequireSystem` authorization policies with a generic `OwnerAuthorizationHandler<TResource>`.
- `IgnoreQueryFilters` whitelist enforced by a unit-test assembly scanner.
- CORS policy allowing credentials from the SPA origin; data-protection key persistence configured.
- Integration test suite covering sign-in, sign-out, account linking, cross-user isolation, and the `IgnoreQueryFilters` guardrail.

## Tasks

### Phase 1 — Configuration & OAuth wiring

- [ ] **T1** — Add NuGet reference for `Microsoft.AspNetCore.Authentication.OpenIdConnect` to the API project and commit the lockfile.
- [ ] **T2** — Define `Auth0OAuthOptions` and `CookieAuthOptions` records under `Auth/Options/`; bind them from `appsettings.json` sections (`Auth:Auth0`, `Auth:Cookie`) via `IOptions<T>` with `ValidateDataAnnotations().ValidateOnStart()`.
- [ ] **T3** — Configure secret sources: `dotnet user-secrets` for local dev (`Auth:Auth0:Domain`, `Auth:Auth0:ClientSecret`, …) and document the env-var mapping (`Auth__Auth0__ClientSecret`, etc.) for Kubernetes; add a `README` section in the API project pointing at both.
- [ ] **T4** — Wire `AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie()` in `Program.cs` with `HttpOnly`, `Secure`, `SameSite=Lax`, sliding 14-day expiration, 30-minute idle timeout, and `LoginPath = "/auth/login"`.
- [ ] **T5** — Register `.AddOpenIdConnect("Auth0", …)` with `CallbackPath = "/signin-auth0"`, `SaveTokens = false`, requested scopes `openid profile email`, and `ClaimActions` mapping `sub` and email/name claims for provisioning.
- [ ] **T6** — In the Auth0 dashboard, enable the **Google** social connection only so Universal Login matches the product promise.
- [ ] **T7** — Configure ASP.NET Core Data Protection with key persistence to a mounted volume path (env-driven); fall back to the default ephemeral store only in the `Development` environment.
- [ ] **T8** — Configure the named CORS policy `SpaWithCredentials`: origin from `Cors:SpaOrigin` env var, `AllowCredentials()`, preflight max-age 1h; register it in the pipeline before `UseAuthentication()`.

### Phase 2 — User provisioning & session endpoints

- [ ] **T9** — Introduce `ExternalIdentityResolver` (scoped service) implementing the resolve-or-link-or-create flow: (1) find by `(Provider, ProviderUserId)`, (2) fall back to `User.Email` match when the provider email is verified, (3) create new `User` + `ExternalIdentity`; persist `ExternalIdentity.EmailAtProvider` on every call.
- [ ] **T10** — Add `Endpoints/AuthEndpoints.cs` exposing `GET /auth/login/{provider}` that validates `returnUrl` as a same-origin relative path (reject `//`, absolute URLs, cross-origin) and issues `ChallengeAsync(provider, new AuthenticationProperties { RedirectUri = returnUrl ?? "/" })`.
- [ ] **T11** — In the cookie `SignInAsync` handler path (the OAuth `OnTicketReceived` / post-callback event), call `ExternalIdentityResolver`, then replace the incoming principal's claims with the canonical set `{ NameIdentifier = User.Id, Email = User.Email, "iana_tz" = User.IanaTimeZone }`.
- [ ] **T12** — Add the one-time time-zone capture flow: when a new `User` is created without a provider-supplied zone, redirect to `/auth/complete-profile`, accept an IANA zone POST (validated against `TimeZoneInfo.GetSystemTimeZones()` or `NodaTime.DateTimeZoneProviders.Tzdb`), persist to `User.IanaTimeZone`, then complete the original `returnUrl`.
- [ ] **T13** — Implement `POST /auth/logout`: `SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)`, return 204, require a valid anti-forgery token.
- [ ] **T14** — Implement `GET /auth/me` returning `{ id, email, displayName, ianaTimeZone }` from `ICurrentUser` + a single `User` lookup; used by the SPA to detect the session.
- [ ] **T14a** — Implement `GET /api/v1/auth/whoami` under the versioned prefix, returning the same shape as `/auth/me` but consumed by the Python `agent` sidecar to resolve the cookie → `User.Id`. Same `RequireUser` policy; same CORS rules. Added here (rather than in plan-007) because the endpoint's purpose is auth-layer identity resolution and it must not be versioned away. Register it once; both the SPA and the sidecar read it.
- [ ] **T15** — Register ASP.NET Core anti-forgery services and apply `ValidateAntiForgeryToken` (or the minimal-API equivalent `RequireAntiforgery()`) to every state-changing auth endpoint.

### Phase 3 — `ICurrentUser` & isolation primitives

- [ ] **T16** — Define `ICurrentUser` (`Id`, `IsAuthenticated`, `IanaTimeZone`) and `ISystemContext` in the domain/application layer; implement `CurrentUserAccessor : ICurrentUser` reading claims from `IHttpContextAccessor.HttpContext.User` and throwing `InvalidOperationException` on `Id` when unauthenticated.
- [ ] **T17** — Register `AddHttpContextAccessor()`, `AddScoped<ICurrentUser, CurrentUserAccessor>()`, and `AddSingleton<ISystemContext, SystemContext>()` in the composition root.
- [ ] **T18** — Add `IUserImpersonationScope` with an `Impersonate(Guid ownerId)` method returning `IDisposable`; it sets an `AsyncLocal<Guid?>` consulted by `CurrentUserAccessor` when there is no `HttpContext` (background-job path).
- [ ] **T19** — Add unit tests for `CurrentUserAccessor`: authenticated claim path, missing-claim throws, impersonation override, and `IsAuthenticated` correctness when claims are absent.

### Phase 4 — EF Core enforcement

- [ ] **T20** — In `AppDbContext.OnModelCreating`, iterate every entity type whose CLR type implements `IOwnedByUser` (marker interface added to every aggregate with `OwnerId` per ADR-005) and call `.HasQueryFilter(e => EF.Property<Guid>(e, "OwnerId") == _currentUser.Id)`; inject `ICurrentUser` into the DbContext constructor.
- [ ] **T21** — Override `AppDbContext.SaveChangesAsync` to iterate `ChangeTracker.Entries<IOwnedByUser>().Where(e => e.State == EntityState.Added)`: stamp `OwnerId = _currentUser.Id` if `Guid.Empty`, throw `InvalidOperationException` if set to any other value that doesn't match.
- [ ] **T22** — Introduce `IgnoreQueryFiltersWhitelist` static class enumerating the two permitted call sites (`Migrator.SeedAsync`, `MaintenanceJobs.PruneOrphans`); add a unit test that scans the compiled API + Infrastructure assemblies via Mono.Cecil (or `System.Reflection.Metadata`) for `IgnoreQueryFilters` calls and fails if any member outside the whitelist invokes it.
- [ ] **T23** — Add `DbContext` factory helper `CreateSystemScope()` that constructs a context using `ISystemContext` (no `ICurrentUser`) for migrator/seed paths; wire `Migrator.SeedAsync` and `MaintenanceJobs.PruneOrphans` to use it.

### Phase 5 — Authorization policies & integration tests

- [ ] **T24** — Register authorization policies in `Program.cs`: `RequireUser` (`RequireAuthenticatedUser()`), `RequireSystem` (`RequireClaim("system", "true")` — issued only by the in-process job runner's principal), and set `RequireUser` as the fallback policy.
- [ ] **T25** — Implement `OwnerAuthorizationHandler<TResource>` (`AuthorizationHandler<OwnerRequirement, TResource>`) that loads `TResource` by route-value `id`, compares `OwnerId` to `ICurrentUser.Id`, and succeeds/fails accordingly; register the generic policy `RequireOwner` which attaches this requirement.
- [ ] **T26** — Add integration test harness (`WebApplicationFactory<Program>`) with in-memory SQLite + a fake cookie handler that mints a principal for a test `User`, so tests can act as user A or user B without running real OAuth.
- [ ] **T27** — Integration test: unauthenticated `GET /todos` returns 401 and no `Set-Cookie` is issued.
- [ ] **T28** — Integration test: user A creates a `TodoItem`, user B's `GET /todos/{id}` returns 403 (via `RequireOwner`) and user B's `GET /todos` does not return user A's row (via query filter).
- [ ] **T29** — Integration test: attempting to `SaveChanges` a `TodoItem` with `OwnerId` set to another user's id throws `InvalidOperationException`; inserting with `OwnerId = Guid.Empty` auto-stamps the current user.
- [ ] **T30** — Integration test: Auth0-shaped sign-in invariants (resolver + persistence) — first login creates `User` + `ExternalIdentity` with provider `auth0`, repeat login reuses the row, a second Auth0 `sub` with the same verified email links without duplicating `User`.
- [ ] **T31** — Integration test: `POST /auth/logout` clears the cookie (response contains `Set-Cookie` with expired date) and subsequent `GET /auth/me` returns 401.

### Phase 6 — Agent sidecar authentication (`AgentService` scheme + `/internal/*`)

This phase lands the second authentication posture described in ADR-006: a service-bearer-plus-`X-Acting-User-Id` scheme used only by the Python `agent` sidecar on `/internal/*` paths. The business `/api/v1/*` surface continues to accept Cookie only — the two schemes must not cross.

- [ ] **T32** — Define `AgentServiceOptions` bound from `Auth:AgentService` config: `Token` (primary) and optional `TokenNext` (for rotation overlap). Both sourced from env vars `AGENT_SERVICE_TOKEN` and `AGENT_SERVICE_TOKEN_NEXT`. Validate on startup: `Token` required; length ≥ 32; `IOptions<T>.ValidateOnStart()`.
- [ ] **T33** — Implement `AgentServiceAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>`: parse `Authorization: Bearer …`, constant-time compare against `Token` then `TokenNext`; on match, parse required `X-Acting-User-Id` header as a Guid (fail 400 if missing/malformed); load the `User` from `AppDbContext.Users` (via a system-scoped context — no `ICurrentUser` yet); construct a `ClaimsPrincipal` with `NameIdentifier = User.Id`, the iana_tz claim, and a marker claim `"agent_service": "true"` for audit; return `AuthenticateResult.Success`. Missing or invalid token → `AuthenticateResult.Fail("invalid_agent_token")`; unknown user → `Fail("unknown_user")`.
- [ ] **T34** — Register the scheme in `Program.cs`: `AddAuthentication().AddScheme<AuthenticationSchemeOptions, AgentServiceAuthenticationHandler>("AgentService", _ => { })`. The scheme is additive — Cookie remains default.
- [ ] **T35** — Add a new `RequireAgentService` authorization policy (`RequireAuthenticatedUser()` + `RequireClaim("agent_service", "true")`) applied in `Endpoints/InternalEndpoints.cs` — implemented in plan-007 where the internal endpoints live, but the *policy* is registered here.
- [ ] **T36** — Extend the ASP.NET Core routing to **refuse** any non-`AgentService` scheme on `/internal/*`: a middleware or endpoint convention that, before authorization, checks the matched authentication scheme against the allow-list for the path prefix and rejects Cookie-authenticated requests under `/internal/*` with 401. Conversely, reject `AgentService`-authenticated requests that land on `/api/v1/*` or `/auth/*` with 401. Document the allow-list in one `AuthenticationPolicy` static class.
- [ ] **T37** — Update `AppDbContext` construction: when the scope's principal has `agent_service=true`, derive `ICurrentUser` from `X-Acting-User-Id` (already in the principal's `NameIdentifier` claim — the handler handled this in T33). Query filter and `SaveChangesAsync` ownership stamping work unchanged. Add a targeted test that asserts no additional code path exists — the handler's claims shape is the single seam.
- [ ] **T38** — Implement `AGENT_SERVICE_TOKEN` rotation runbook: a short `scripts/rotate-agent-token.ps1` that generates a fresh token, writes to the Kubernetes `Secret` via `kubectl`, rolls both the `api` and `agent` Deployments, then clears the `TokenNext` slot after 10 minutes of overlap. Add a one-page `docs/runbooks/rotate-agent-service-token.md` describing the procedure and the audit log lines to watch.
- [ ] **T39** — Integration test: a request to `/internal/messages` with a valid token + `X-Acting-User-Id` for User A can create a `Message` row for User A's conversation, and the same request with `X-Acting-User-Id` for User B on User A's conversation **is rejected** (cross-user protection still applies because the loaded `Conversation` has `OwnerId = A`, not B).
- [ ] **T40** — Integration test: a request to `/api/v1/todos` with the `AgentService` bearer (no cookie) returns 401. A request to `/internal/messages` with a Cookie (no bearer) returns 401. A valid rotation scenario (primary → next) accepts both tokens during the overlap.
- [ ] **T41** — Integration test: log scrubbing — assert that the structured-log output for any `/internal/*` request contains the `X-Acting-User-Id` value but never the bearer token value (regex check).

## Done when

- [ ] All tasks above complete.
- [ ] ADR's Compliance & Review rules hold: no new identity provider, no JWT/localStorage token model, no `IgnoreQueryFilters` call sites outside the whitelist, every user-scoped aggregate is registered for the global query filter, every business endpoint declares `RequireUser` (or `RequireOwner`).
- [ ] Integration test: user A cannot GET, PATCH, or DELETE user B's `TodoItem` even with a guessed id — query filter returns "not found" and `RequireOwner` returns 403.
- [ ] Integration test: sign-in flow works end-to-end for Auth0 (Google connection), including account linking by verified email when a second Auth0 subject appears for the same email.
- [ ] Static-analysis test fails the build if `IgnoreQueryFilters` is introduced anywhere outside `Migrator.SeedAsync` or `MaintenanceJobs.PruneOrphans`.
- [ ] `dotnet user-secrets` works locally without any secret in source; secrets are sourced from env vars in non-dev environments.
- [ ] `POST /auth/logout` returns 204, clears the cookie, and rejects missing anti-forgery tokens on state-changing routes.
- [ ] `GET /api/v1/auth/whoami` is reachable under `RequireUser`, returns the Python sidecar the fields it needs (`id`, `displayName`, `ianaTimeZone`), and is tested by a contract test that asserts the response shape is stable (shape changes require an ADR amendment because the sidecar consumes it).
- [ ] `/internal/*` accepts only the `AgentService` scheme; `/api/v1/*` accepts only Cookie. Crossing either way → 401. The allow-list lives in one `AuthenticationPolicy` class and is referenced by every internal endpoint.
- [ ] `AGENT_SERVICE_TOKEN` rotation works: setting `AGENT_SERVICE_TOKEN_NEXT`, rolling pods, then clearing `TokenNext` results in zero auth failures in logs for the overlap window.
- [ ] No log line anywhere contains the bearer token value (static regex check + a runtime integration-test assertion on sample log output).
