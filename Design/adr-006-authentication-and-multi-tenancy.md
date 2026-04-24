# ADR-006: Authentication & Multi-tenancy

**Status:** Accepted
**Date:** 2026-04-20 

## Context

[`features.md`](features.md) Area E commits us to two non-negotiables in v1:

1. **Sign in with Google via Auth0.** No new password to remember on Violet. No email/password sign-up (explicit pitch exclusion). The API registers **only** the Auth0 OIDC scheme—no additional native OAuth providers.
2. **Per-user data isolation.** "Your tasks are yours; no one else can see them, ever."

The pitch's promise is not "we have access controls" — it is "no one else can see them." That is a **strict tenant boundary** between Users, enforced at every layer that can see a row, not just at the controller. A bug in one endpoint must not become a data leak.

This ADR owns identity and isolation across the system. It does **not** own:

- HTTP error semantics for 401/403 — those are part of the canonical status mapping in [ADR-007](adr-007-backend-api.md), which references this ADR.
- The `OwnerId` *column* — that's defined in [ADR-005](adr-005-data-model.md). This ADR owns *populating and filtering* it.
- Frontend login UI — that's in [ADR-008](adr-008-frontend-components.md), which references the flow defined here.

Tools invoked by the agent execute against the API as the current authenticated user (see [ADR-001](adr-001-conversational-agent.md)). The isolation guarantees here therefore apply transitively to every agent-initiated mutation.

## Decision

### Identity provider

- **Auth0** via `Microsoft.AspNetCore.Authentication.OpenIdConnect` (single OIDC authority).
- **Google** is enabled only inside the Auth0 tenant as a **social connection** (Universal Login). The ASP.NET Core host registers one external scheme, `Auth0`, with callback `/signin-auth0`. No direct `AddGoogle()` or other parallel OAuth handlers on the API.

### Token / session model

**HTTP-only, Secure, SameSite=Lax cookie session.**

- Configured via `AddAuthentication().AddCookie()` with sliding expiration (14 days; 30 minutes idle timeout).
- The cookie is opaque to the client; no client-side token parsing.
- CSRF defense via SameSite=Lax for navigations + an explicit anti-forgery token on state-changing endpoints.

### OAuth flow (sign-in)

```
Frontend                        API                          Auth0
   │                             │                                │
   │  GET /auth/login/Auth0 ────►│                                │
   │                             │  302 Location: /authorize ───►
   │ ◄── 302 Location ───────────│                                │
   │                             │                                │
   │  user signs in (e.g. Google connection in Universal Login)   │
   │ ◄────────────────── 302 to /signin-auth0?code=… ─────────────│
   │                             │                                │
   │  GET /signin-auth0?code=…───►│                                │
   │                             │ ─ code exchange + userinfo ───►│
   │                             │ ◄── ID token claims ─────────── │
   │                             │                                │
   │                             │  resolve-or-create User        │
   │                             │  set auth cookie               │
   │ ◄── 302 to / (or saved URL)─│                                │
```

`/auth/login/{provider}` endpoints accept an optional `returnUrl` query param (validated as a same-origin relative path) so the frontend can deep-link after sign-in.

### User provisioning

On the first successful OAuth callback for a `(Provider, ProviderUserId)` pair:

1. Look up `ExternalIdentity` by `(Provider, ProviderUserId)`. If found → load the linked `User`.
2. If not found, look up `User` by verified email from the provider profile. If found → attach a new `ExternalIdentity` (account linking by email).
3. If still not found → create a new `User`, populate `DisplayName`, `Email`, `IanaTimeZone` (browser-supplied via a one-time form on first login if the provider doesn't supply it), and attach the `ExternalIdentity`.

`ExternalIdentity.EmailAtProvider` is stored for audit; the canonical user email is `User.Email`, updatable in profile settings later.

### `ICurrentUser` service

```csharp
public interface ICurrentUser
{
    Guid Id { get; }                    // throws if not authenticated
    bool IsAuthenticated { get; }
    string IanaTimeZone { get; }
}
```

- Registered with `AddScoped`. Populated from `HttpContext.User` claims in a single `CurrentUserAccessor`.
- Injected anywhere the request needs the caller's identity: handlers, the EF Core query filter, the agent tool layer.
- A separate `ISystemContext` exists for background jobs (Hangfire) where there is no HTTP context — it is *not* a User and cannot satisfy `ICurrentUser`. Background jobs that act on a User's data must impersonate that User explicitly via a scoped `using (_userScope.Impersonate(ownerId)) { … }` pattern.

### Per-user data isolation enforcement

Three independent layers, all required, all tested:

1. **EF Core global query filter (primary).**
   ```csharp
   modelBuilder.Entity<TodoItem>()
       .HasQueryFilter(t => t.OwnerId == _currentUser.Id);
   ```
   Applied in `OnModelCreating` for **every aggregate that carries `OwnerId`** (i.e. everything except `User` itself). Uses a captured `ICurrentUser` reference; `DbContext` is per-request scoped.

2. **`OwnerId` set in `SaveChangesAsync` override.**
   On every insert of an entity carrying `OwnerId`, if the value is `Guid.Empty`, populate it from `_currentUser.Id`. If it is set to a value that doesn't match `_currentUser.Id`, **throw** — that is a programming error.

3. **Authorization policy at the endpoint boundary.**
   Every business endpoint declares `.RequireAuthorization("RequireUser")`. The default policy denies anonymous. A second policy `RequireOwner` is used on routes that take a resource id (`/todos/{id}`); it loads the resource and checks `OwnerId == _currentUser.Id` before the handler runs. This is *defense in depth* — the query filter alone would also prevent the load, but failing fast at 403 gives clearer errors.

Bypassing the query filter requires `IgnoreQueryFilters()`, which is forbidden outside two named admin paths:

- `Migrator.SeedAsync(...)` — runs once per env in non-prod.
- `MaintenanceJobs.PruneOrphans(...)` — runs as a background system job, not on behalf of any user.

A custom Roslyn analyzer (or a unit test scanning the assembly) flags any other call site.

### Authorization policies

| Policy | Requirement | Used by |
|--------|-------------|---------|
| `RequireUser` | Authenticated User present | Every business endpoint |
| `RequireOwner` | `RequireUser` + the addressed resource's `OwnerId == CurrentUser.Id` | Endpoints with `/{id}` parameters |
| `RequireSystem` | Caller is the in-process job runner (no human) | Maintenance endpoints (none exposed externally in v1) |

Roles are not used in v1 — there is one persona of API caller (the user themselves). Admin tooling, when added, will be a separate app, not an `Admin` role on the consumer API.

### Sign-out

`POST /auth/logout` clears the cookie and returns 204. Frontend redirects to `/login`.

### Agent sidecar authentication (the Python `agent` container)

The Python `agent` service ([ADR-001](adr-001-conversational-agent.md)) sits behind the same Traefik ingress as `api` and receives the same session cookie on chat SSE requests. It participates in this ADR's per-user isolation model via two distinct channels:

**1. Cookie passthrough for tool calls (the rule, not the exception).**

Every tool invocation by the agent is an HTTP call to a public `/api/v1/*` endpoint with the **user's cookie forwarded unchanged**. The standard `RequireUser` / `RequireOwner` policies apply. From the .NET API's perspective, a tool call is indistinguishable from a call the frontend could have made. The agent has no special identity on tool calls.

**2. Service-to-service bearer for internal endpoints (the narrow exception).**

Two kinds of work can't be done as the user's cookie:
- Resolving the cookie → User.Id (`GET /api/v1/auth/whoami` — exposed publicly; returns the current user's id, display name, time zone from the claims — no secrets).
- Persisting a message or loading prompt context *before* the LLM turn runs (`/internal/*` endpoints).

For the internal endpoints only, the agent authenticates with a **shared bearer token** `AGENT_SERVICE_TOKEN` (env var, sourced from Kubernetes `Secret`, rotated like any credential). Every request to `/internal/*` requires:

| Header | Purpose |
|--------|---------|
| `Authorization: Bearer <AGENT_SERVICE_TOKEN>` | Authenticates the caller as the agent sidecar |
| `X-Acting-User-Id: <guid>` | Declares the user this action is on behalf of |

A new authentication handler (`AgentServiceAuthenticationHandler`) validates both headers, resolves the User, and populates `ICurrentUser` for the scoped request *as that user* — so the global query filter and `OwnerId` write enforcement work unchanged. If either header is missing or invalid → 401. If the token is valid but the user does not exist → 403.

The handler is mounted **only on `/internal/*` routes** via a dedicated authentication scheme (`AgentService`). Business endpoints (`/api/v1/*`) continue to use the Cookie scheme only — the service token is not a credential that can reach CRUD endpoints.

**Internal endpoints (owned by ADR-007, called by the agent):**

| Method | Path | Purpose |
|--------|------|---------|
| `POST` | `/internal/messages` | Persist a `Message` (user or assistant) for the acting user's conversation |
| `GET` | `/internal/conversations/{id}/context` | Last N messages + profile bundle for prompt assembly |
| `POST` | `/internal/score-nudges` | Background prioritization (Haiku) hook — agent-side work invoked by Hangfire |
| `POST` | `/internal/weekly-review` | Hangfire hook that asks the agent to compose the weekly review payload |

Treat `/internal/*` as a reserved path prefix — **no business endpoint may live there**, and no endpoint outside `/internal/*` may accept `AGENT_SERVICE_TOKEN`.

### Secret rotation — `AGENT_SERVICE_TOKEN`

- Stored as a Kubernetes `Secret`, mounted as an env var on both the `api` and `agent` Deployments.
- Rotation: generate a new token, update the Secret, roll both Deployments. A brief window of overlap is handled by the handler accepting two values (`AGENT_SERVICE_TOKEN` and `AGENT_SERVICE_TOKEN_NEXT`) during rotation.
- Rotate on: suspected leak, contributor departure, and on an annual schedule.
- Never logged. Every internal-endpoint log line records the `X-Acting-User-Id` claim, **not** the token.

### CORS

Two origins in v1: the frontend SPA origin (configured via env var) and the API origin itself. CORS allows credentials so the cookie travels. Preflight cache: 1 hour.

### Secret handling

- Provider client secrets in environment variables (never in source).
- In Kubernetes, sourced from a `Secret` mounted as env vars (per the deployment design referenced in ADR-003).
- Local dev uses `dotnet user-secrets`.
- Cookie auth signing key: ASP.NET Core data protection with key persistence to a mounted volume (single instance) or a shared key store (multi-instance — out of scope for v1's single-instance MVP).

## Rationale

- **Cookie session over JWT.** The frontend is a same-origin PWA. Cookies give us automatic CSRF defense via SameSite, free revocation (delete the cookie row in the future when revocation matters), and zero token-handling complexity in JS. JWT bearer is the right call when there are multiple consumers (mobile apps, third-party APIs) — neither exists in v1, and we can add a `Bearer` scheme alongside Cookie later without breaking the cookie path.
- **OAuth-only.** Pitch excludes email/password. Building it "for completeness" would add password reset, email verification, lockout, and breach-monitoring scope for a feature the product doesn't want.
- **Three isolation layers, not one.** Query filter is the *guarantee*; `OwnerId` enforcement on insert prevents poisoned writes; `RequireOwner` produces clean 403s and surfaces bugs earlier than data filters do. Each layer has independent failure modes; the user-facing promise ("no one else can see them, ever") is too important to gate on one mechanism.
- **`IgnoreQueryFilters` strictly enumerated.** The most common multi-tenancy bug is "I just needed to bypass the filter for this one report." Whitelist + analyzer prevents that.
- **Account linking by verified email.** If Auth0 ever issues a different `sub` for the same verified email (e.g. connection changes), linking attaches a new `ExternalIdentity` to the existing `User` instead of creating a duplicate account.
- **Time zone captured at first login.** Due-date semantics ("due today") are nonsensical without it; deferring this would break Area B features for any non-UTC user from day one.

## Consequences

### Positive

- The pitch's "no one else can see them, ever" promise has a concrete, layered, testable enforcement story.
- Onboarding is one click — no email verification flow, no password.
- Adding another social connection in Auth0 later is mostly tenant configuration; the API keeps a single OIDC scheme.
- Background jobs cannot accidentally read across users — there is no `ICurrentUser` for them to inject.

### Negative

- The query filter relies on a captured scoped service; if a `DbContext` is constructed *outside* a request scope (e.g. in a startup migration), filters get a null user and queries throw. Mitigation: explicit `using (var scope = …)` patterns in non-request code, plus the `IgnoreQueryFilters` whitelist.
- Cookie auth ties the API and SPA to same-site origins. A future native app or third-party integrator will need a Bearer JWT scheme added — additive, but real work.
- A user who loses access to their Google account may lose Auth0 access until they recover with Google or you add another Auth0 connection. We cannot solve full account recovery in v1 without email/password (excluded). Documented; revisit only if it bites a real user.

## Alternatives Considered

- **JWT bearer tokens stored in localStorage.** Rejected — XSS-stealable, requires manual CSRF, no revocation story, no concrete v1 benefit.
- **JWT bearer tokens in HTTP-only cookies.** Rejected — combines the worst of both: cookie semantics with token-blob payload. If we go bearer, it's because of a non-browser client; otherwise plain cookie session is simpler.
- **Multiple native OAuth providers registered directly on the API.** Superseded — operating **Auth0** as the single OIDC authority keeps one callback, centralized MFA/policy options, and Google-only social login aligned with the pitch without maintaining parallel OAuth integrations in `Program.cs`.
- **Microsoft Entra External ID (managed IdP).** Not chosen for v1; Auth0 covers the managed-IdP role for this codebase.
- **Pure endpoint-level authorization without a query filter.** Rejected — one missed `[Authorize]` is one cross-tenant leak. Query filter makes the failure mode "no rows returned" instead of "someone else's rows returned."
- **Separate database / schema per User.** Rejected — operationally absurd at v1 scale; reconsidered if/when a Team feature lands and a tenant becomes a Team rather than a User.

## Compliance & Review

This ADR owns:

- OAuth / OIDC integration (Auth0; Google connection in tenant)
- Cookie session model and CSRF posture
- User provisioning and account linking
- `ICurrentUser` contract and population
- EF Core global query filter on `OwnerId`
- `OwnerId` enforcement in `SaveChangesAsync`
- Authorization policies (`RequireUser`, `RequireOwner`, `RequireSystem`)
- `IgnoreQueryFilters` whitelist
- CORS configuration for cookie auth
- Secret handling for provider credentials
- **Agent sidecar authentication posture:** cookie passthrough for tool calls; service-bearer + `X-Acting-User-Id` on `/internal/*` only
- `/api/v1/auth/whoami` endpoint contract (returns claims for the current cookie)
- `AGENT_SERVICE_TOKEN` rotation procedure

A PR may not, without amending this ADR:

- Add a new identity provider, third-party login, or email/password flow.
- Switch the token model to JWT or to localStorage storage.
- Call `IgnoreQueryFilters` outside the named whitelist.
- Add a new aggregate that needs to be user-scoped without registering it for the global query filter.
- Bypass `RequireUser` on a business endpoint without an explicit ADR-level justification.
- Accept `AGENT_SERVICE_TOKEN` on any path outside `/internal/*`.
- Accept a Cookie credential on any path inside `/internal/*`.
- Omit the `X-Acting-User-Id` header on an internal endpoint.
- Let the agent sidecar forward anything other than the caller's cookie on tool calls (no service-token escalation into `/api/v1/*`).

A PR adding a new endpoint must:

1. Apply `RequireUser` (or `RequireOwner` for resource-id routes).
2. Add at least one integration test asserting that User A cannot read or mutate User B's resource via that endpoint.
3. Confirm via the analyzer (or a focused unit test) that no `IgnoreQueryFilters` was introduced.
