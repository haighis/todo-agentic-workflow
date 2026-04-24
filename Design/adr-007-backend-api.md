# ADR-007: Backend API

**Status:** Accepted
**Date:** 2026-04-20

## Context

[`features.md`](features.md) Areas A–F together require an HTTP surface that:

- Accepts agent-initiated tool calls (Area A) at the same auth bar as the human-driven UI.
- Streams chat responses (Area A).
- Serves the classic list/form fallback (Area A) with predictable REST semantics.
- Supports the proactive scheduler reading and writing the same data the user does (Area C).
- Exposes notification preferences (Area D).
- Stays cleanly typed for a generated TypeScript client consumed by Vue (Area F).

This ADR owns the **HTTP contract** and the **request lifecycle inside the API**. It builds on:

- [ADR-005](adr-005-data-model.md) — what entities exist and how they're shaped.
- [ADR-006](adr-006-authentication-and-multi-tenancy.md) — every business endpoint runs as an authenticated User; isolation is enforced by the query filter.

It does **not** own:

- Identity / sign-in flow (ADR-006).
- Frontend consumption patterns (ADR-008).
- Agent prompt or tool-call semantics (ADR-001). The SSE endpoint itself is **hosted by the Python `agent` sidecar** (see *Endpoint split: `api` vs `agent` sidecar* below); this ADR still defines the SSE envelope and the `/internal/*` contract the sidecar consumes.
- Notification dispatch (ADR-002) — though the *preference endpoints* are designed here.

## Decision

### Endpoint split: `api` vs `agent` sidecar

The ingress (Traefik) routes `/api/v1/*` by path prefix. **All CRUD, auth, preferences, and operational endpoints** land on the `api` service (ASP.NET Core). **The chat SSE endpoint** lives on the `agent` service (Python, ADR-001). **Internal endpoints** (`/internal/*`) live on `api` and are called exclusively by the `agent` sidecar.

| Path(s) | Service | Reason |
|---------|---------|--------|
| `/api/v1/conversations/{id}/messages` (POST, SSE) | `agent` (Python) | The agent owns the turn loop, the LLM call, and token streaming. Hosting the SSE endpoint in-process avoids a proxy hop per token. |
| All other `/api/v1/*` | `api` (.NET) | Full CRUD + auth + preferences. |
| `/internal/*` | `api` (.NET) | Service-to-service only. Auth via `AGENT_SERVICE_TOKEN` + `X-Acting-User-Id` (ADR-006). |
| `/health`, `/health/ready`, `/metrics`, `/swagger` | `api` and `agent` each expose their own | Operational. |
| `/signin-{provider}`, `/auth/*` | `api` (.NET) | OAuth lives with the cookie-issuing side. |

The frontend URL map is unchanged — consumers see a single `/api/v1/...` surface. Traefik is the one place that knows about the split.

### Runtime style

**ASP.NET Core 8 Minimal APIs + MediatR (CQRS)** for the `api` service. The `agent` service uses FastAPI (ADR-001) — not covered by the conventions below.

- Endpoints are grouped by aggregate in extension methods: `app.MapTodoEndpoints()`, `app.MapGoalEndpoints()`, `app.MapConversationEndpoints()`, `app.MapNotificationEndpoints()`, `app.MapAuthEndpoints()`. Each lives in `TodoApp.API/Endpoints/<Aggregate>Endpoints.cs`.
- Each endpoint is a thin lambda: parse → map DTO to Command/Query → `ISender.Send(...)` → map result to response. **No business logic in endpoints.**
- Cross-cutting concerns live in MediatR pipeline behaviors (validation, logging, metrics) or middleware (auth, exception → ProblemDetails, correlation ID), never in handlers.
- Endpoints declare `.WithOpenApi()`, `.Produces<T>(status)`, `.WithName(...)` so the generated OpenAPI spec is complete without manual editing.

### URL and resource model

- All business endpoints under `/api/v{N}/`. Ship `v1`. New `v` only on breaking change (see *Versioning*).
- Resources are plural nouns: `/todos`, `/lists`, `/goals`, `/conversations`, `/notification-preferences`.
- Sub-resources nest one level: `/lists/{listId}/todos`, `/conversations/{conversationId}/messages`.
- Verbs only as sub-actions when a state transition doesn't fit PUT/PATCH:
  - `POST /todos/{id}/complete`
  - `POST /todos/{id}/defer` (increments `DeferralCount` and updates `DueDate`)
  - `POST /goals/{id}/decompose` (triggers agent decomposition)
  - `POST /conversations/{id}/messages` (sends a user message; SSE response — see below)
- Operational endpoints sit at the root, unversioned: `/health`, `/health/ready`, `/metrics`, `/swagger`.

### Endpoint catalogue (v1)

This is the contract surface. Detail (DTOs, validation) lives in code; this table fixes the shape.

| Method | Path | Purpose | Auth |
|--------|------|---------|------|
| `POST` | `/auth/login/{provider}` | Begin OAuth (returns 302) | Anonymous |
| `GET` | `/signin-{provider}` | OAuth callback | Anonymous |
| `POST` | `/auth/logout` | Clear cookie | RequireUser |
| `GET` | `/api/v1/auth/whoami` | Return current user claims (id, displayName, ianaTimeZone) for the cookie. Consumed by the agent sidecar to resolve the user on an incoming SSE request. Also usable by the frontend on boot. | RequireUser |
| `GET` | `/api/v1/me` | Current user profile | RequireUser |
| `PATCH` | `/api/v1/me` | Update display name, time zone | RequireUser |
| `GET` | `/api/v1/lists` | List the user's lists | RequireUser |
| `POST` | `/api/v1/lists` | Create a list | RequireUser |
| `GET` | `/api/v1/lists/{id}` | Get one list | RequireOwner |
| `PATCH` | `/api/v1/lists/{id}` | Update list | RequireOwner |
| `DELETE` | `/api/v1/lists/{id}` | Delete list (hard) | RequireOwner |
| `GET` | `/api/v1/todos` | List todos (filterable, paged) | RequireUser |
| `POST` | `/api/v1/todos` | Create todo | RequireUser |
| `GET` | `/api/v1/todos/{id}` | Get one todo | RequireOwner |
| `PATCH` | `/api/v1/todos/{id}` | Partial update | RequireOwner |
| `DELETE` | `/api/v1/todos/{id}` | Delete todo (hard) | RequireOwner |
| `POST` | `/api/v1/todos/{id}/complete` | Mark complete | RequireOwner |
| `POST` | `/api/v1/todos/{id}/defer` | Defer due date | RequireOwner |
| `GET` | `/api/v1/goals` | List goals | RequireUser |
| `POST` | `/api/v1/goals` | Create goal | RequireUser |
| `GET` | `/api/v1/goals/{id}` | Get goal + decomposed todos | RequireOwner |
| `PATCH` | `/api/v1/goals/{id}` | Update goal | RequireOwner |
| `POST` | `/api/v1/goals/{id}/decompose` | Trigger agent decomposition | RequireOwner |
| `GET` | `/api/v1/today` | Aggregated "today" view (overdue + due today + agent suggestions) | RequireUser |
| `GET` | `/api/v1/conversations` | List recent conversations | RequireUser |
| `POST` | `/api/v1/conversations` | Start a new conversation | RequireUser |
| `GET` | `/api/v1/conversations/{id}` | Get conversation + messages | RequireOwner |
| `POST` | `/api/v1/conversations/{id}/messages` | Send user message; **streams** assistant reply via SSE. **Hosted by the `agent` sidecar** (Python), not the .NET `api`. Traefik routes this exact path to `agent`. | RequireOwner (cookie-based, validated by the agent via `/api/v1/auth/whoami`) |
| `GET` | `/api/v1/notification-preferences` | Get preferences | RequireUser |
| `PUT` | `/api/v1/notification-preferences` | Replace preferences | RequireUser |
| `POST` | `/api/v1/notification-preferences/channels/{channel}/test` | Send test notification | RequireUser |
| `GET` | `/api/v1/scheduled-jobs` | List the user's queued nudges/reminders | RequireUser |
| `DELETE` | `/api/v1/scheduled-jobs/{id}` | Cancel a queued job | RequireOwner |

### Internal endpoints (sidecar-only)

These endpoints live on `api` but are reachable only by the `agent` sidecar via the `AgentService` authentication scheme (see ADR-006). The `Authorization: Bearer <AGENT_SERVICE_TOKEN>` and `X-Acting-User-Id: <guid>` headers are required; anonymous callers get 401, wrong token gets 401, valid token for a missing user gets 403. The scheme is mounted only on `/internal/*`; the router explicitly refuses these paths from the public Cookie scheme.

| Method | Path | Purpose | Auth |
|--------|------|---------|------|
| `POST` | `/internal/messages` | Persist a `Message` (user or assistant turn) to the acting user's conversation | `AgentService` |
| `GET` | `/internal/conversations/{id}/context` | Return last N messages + profile bundle + today summary for prompt assembly | `AgentService` |
| `POST` | `/internal/score-nudges` | Background-scored prioritization reasons (Haiku); called by Hangfire worker into the agent, which calls this back to commit results | `AgentService` |
| `POST` | `/internal/weekly-review` | Commit a weekly-review payload produced by the agent | `AgentService` |

The contract for these endpoints is simple JSON (no SSE, no pagination envelope). They are not versioned — changes land as coordinated `api` + `agent` PRs, never as a breaking change consumed by an outside client.

### Status codes (canonical mapping)

| Outcome | Status |
|---------|--------|
| Successful read | `200 OK` |
| Successful creation | `201 Created` + `Location` |
| Successful mutation, no body | `204 No Content` |
| Successful mutation, body returned | `200 OK` |
| Caller sent malformed request (parse error, unknown enum) | `400 Bad Request` |
| Caller failed validation | `422 Unprocessable Entity` |
| Authentication missing or invalid | `401 Unauthorized` |
| Authenticated but not allowed (per ADR-006) | `403 Forbidden` |
| Resource not found | `404 Not Found` |
| Illegal state transition (e.g. complete an already-completed todo) | `409 Conflict` |
| Idempotency key reused with different payload | `422 Unprocessable Entity` |
| Rate limit exceeded | `429 Too Many Requests` + `Retry-After` |
| Unhandled server fault | `500 Internal Server Error` |
| Dependency unavailable (DB, LLM, notification provider) | `503 Service Unavailable` |

`400` vs `422` is non-negotiable: `400` means "I cannot parse this", `422` means "I parsed it and it's wrong." Frontend (ADR-008) relies on the split for toast vs per-field surfacing.

### Error format

Every non-2xx response is RFC 7807 `ProblemDetails`. Validation errors extend it with an `errors` dictionary keyed by field path. Handlers throw typed exceptions (`NotFoundException`, `ValidationException`, `ConflictException`, `ForbiddenException`); a single `ExceptionToProblemDetailsHandler` (an `IExceptionHandler`) does the mapping. Handlers never call `Results.Problem(...)` directly.

```json
{
  "type": "https://docs.todo-app.example/errors/validation",
  "title": "Validation Error",
  "status": 422,
  "detail": "One or more validation errors occurred.",
  "instance": "/api/v1/todos",
  "traceId": "00-abc123-def456-00",
  "errors": { "title": ["Title is required."] }
}
```

`traceId` is the W3C `traceparent` value (propagated when present, generated when absent). Same value used in structured logs, so a support ticket with a `traceId` finds the request in seconds.

### Validation

- **FluentValidation runs as a MediatR pipeline behavior**, before the handler. Failed validation throws `ValidationException` → `422`.
- Validators run against the **Command/Query record**, not the HTTP DTO. Endpoints map DTO → Command via a private mapper so wire shape and internal shape evolve independently.
- Domain invariants (e.g. "a completed todo cannot be re-completed") are enforced inside the aggregate; they throw `DomainException` → `409`.

### Pagination, filtering, sorting

- **Offset pagination for v1.** `?page=1&pageSize=20` (max 100). The expected dataset (single user, low-thousands of todos) doesn't justify cursor pagination yet. Response envelope reserves `nextCursor` so the migration is non-breaking:

```json
{
  "items": [ ... ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 137,
  "nextCursor": null
}
```

- Filters are flat query params: `?status=active&priority=high&listId=…&search=…&dueOn=today`. No filter DSL. If a future need exceeds this, add `POST /todos:search` (the colon segment marks a non-resource verb) rather than overload `GET`.
- `?sortBy=<field>&sortDir=asc|desc`. `sortBy` is a server-side enum; unknown values yield `400`.
- `X-Total-Count` header mirrors `totalCount`; the body is canonical.

### Idempotency

- Unsafe verbs (`POST`, `PATCH`, `DELETE`) **accept** an optional `Idempotency-Key` header (UUID). When present, the server stores `(OwnerId, key, request hash, response)` in an in-process cache (24h TTL).
- Replay with same key + same hash → original response replayed.
- Replay with same key + different hash → `422`.
- **Motivation: network retry safety**, not offline. The pitch excludes offline editing; idempotency keys cover the case where the frontend retries a request that the server already processed.
- In-process cache is **acceptable for v1's single-instance MVP**. Multi-instance deployment requires a shared store (e.g. Redis) — tracked in `features.md` Future / Deferred alongside the PostgreSQL migration.

### Server-Sent Events (chat streaming)

`POST /api/v1/conversations/{id}/messages` is **hosted by the Python `agent` sidecar** (ADR-001), not the .NET `api`. Traefik routes this exact path to `agent`. This ADR still owns the wire contract — the agent must honor it verbatim.

- Request body: the user message.
- Response: `text/event-stream`. Events (payload shapes owned by ADR-001):
  - `event: token` — incremental assistant text chunk.
  - `event: tool_call` — agent invoked a tool; payload is the tool name and arguments (shown to user as a "doing X" affordance).
  - `event: tool_result` — tool returned; payload includes whether it succeeded.
  - `event: done` — stream complete; payload is the persisted `Message.Id`.
  - `event: heartbeat` every 15 seconds during long turns (proxy-buffering defense).
  - `event: error` — fatal error; stream closes.
- The connection terminates with a final `done` or `error` event. The client is expected to read until termination.
- The handler in the agent runs only after the agent has validated the caller's cookie via `GET /api/v1/auth/whoami` on the .NET `api`, and only for conversations whose `OwnerId` matches the caller (the agent uses `GET /internal/conversations/{id}/context`, which the .NET side scopes to `X-Acting-User-Id`).
- Backpressure: if the client disconnects mid-stream, the agent cancels the outstanding OpenRouter call (token cost containment) and persists the partial assistant message with `Status = Truncated` via `POST /internal/messages`.

### Versioning

- **URL segment only.** `/api/v1/...`. No header-based versioning — invisible to logs, dashboards, and Traefik route configs.
- Additive changes (new optional field, new endpoint) ship in the current version.
- Breaking changes (removed field, changed type, changed semantics) → new `v(N+1)`.
- When `v2` ships, `v1` enters a documented deprecation window of **at least 90 days**. Deprecated endpoints emit `Deprecation: true` and `Sunset: <RFC 1123 date>` response headers and increment a `deprecated_endpoint_calls_total{route}` metric so we can prove zero traffic before removal.

### Cross-cutting middleware ownership

| Concern | Owner | Notes |
|---------|-------|-------|
| Correlation / trace ID | `CorrelationIdMiddleware` | Reads `traceparent`; generates if absent; pushes to log scope |
| Request logging | `Serilog.AspNetCore` | Structured JSON to stdout |
| HTTP metrics | `prometheus-net` | RED metrics keyed by route template, not raw URL |
| Authentication | ASP.NET Core cookie auth | See ADR-006 |
| Authorization | ASP.NET Core policies | `RequireUser`, `RequireOwner` (ADR-006) |
| Anti-forgery | Built-in | Required on all unsafe verbs |
| Exception → ProblemDetails | `IExceptionHandler` | Single class, see error format |
| Rate limiting | Built-in `AddRateLimiter` | Sliding window: 100 req/min/user across `/api/*`; 10 req/min/user on `POST /conversations/*/messages` |
| Validation | MediatR pipeline behavior | FluentValidation, against Command (not DTO) |

### OpenAPI generation

- `Microsoft.AspNetCore.OpenApi` + Swagger UI at `/swagger`.
- Spec generated at build (`dotnet build` produces `swagger.json` as a post-build artifact).
- Frontend `npm` script runs `openapi-generator-cli` against `swagger.json` to regenerate `frontend/src/api/generated/`.
- Broken spec **fails the frontend build** (treated as a feature, not a bug — drift detected at build time).
- Each endpoint declares `.Produces<T>(StatusCodes.Status200OK)` and `.ProducesProblem(StatusCodes.Status404NotFound)` etc., so the spec accurately documents every response.

## Rationale

- **Minimal APIs over MVC.** Controllers add a layer (filters, model binders, conventions) that we then opt out of for clean OpenAPI. Endpoint groups give equivalent structure with less ceremony and better startup performance.
- **CQRS via MediatR.** Smallest abstraction that lets validation, logging, retries, and metrics live as composable pipeline behaviors. Alternative — fat services with cross-cutting concerns sprinkled inside — makes the request lifecycle invisible and per-operation behavior hard to test.
- **RFC 7807 ProblemDetails.** Documented standard with first-class .NET 8 support. Inventing a custom envelope would force every client (including the generated TS client) to special-case error parsing.
- **URL versioning.** Visible in every log line, every Grafana panel, every Traefik route config.
- **Offset pagination for v1.** Cursor is correct but premature for the dataset size. Reserving `nextCursor` makes the migration additive.
- **Idempotency keys without offline.** The pitch removes the "offline mutation queue" justification, but network retries still happen — phone goes through a tunnel, browser tab is reloaded mid-POST. Idempotency keys are cheap insurance.
- **SSE for chat.** Half-duplex streaming is exactly what the chat needs (server pushes tokens; client doesn't push back during a turn). WebSockets add full-duplex complexity (heartbeats, reconnection logic, frame protocols) for no v1 win. SSE is plain HTTP — it goes through every load balancer and proxy without special config.

## Consequences

### Positive

- Endpoints are uniformly thin and trivially testable. The interesting tests live against handlers, not HTTP.
- Adding a new operation is mechanical: write a Command/Query + handler + validator, register one endpoint, ship.
- The error contract is stable, machine-readable, and identical on every endpoint — frontend's error handling becomes one function, not per-call branches.
- Observability is free per request: `traceId`-linked log line, RED metric keyed by route template, OTel span when enabled.
- Versioning + deprecation discipline gives a credible answer to "can we change this?" without breaking unknown clients.

### Negative

- MediatR adds a runtime dependency and a small reflective cost per request (sub-millisecond, well within latency budgets). Acceptable.
- "Endpoint → DTO → Command → Handler → Domain" has more moving parts than calling a service from a controller. Mitigated by templates and a cookbook entry. Consistency payoff outweighs the file count.
- In-process idempotency cache is single-instance only. Documented; tracked alongside PostgreSQL migration.
- SSE has known issues with some corporate proxies that buffer responses. Mitigation: send `event: heartbeat` every 15 seconds during long agent turns to keep the connection visibly active.

## Alternatives Considered

- **Controller-based MVC.** Rejected as primary style — see *Rationale*. Not forbidden if a future endpoint legitimately needs MVC features (complex model binding, action filters), but the default is Minimal API.
- **GraphQL (HotChocolate).** Rejected — single-aggregate-cluster API doesn't benefit from query flexibility, and the cost (schema management, depth limiting, N+1 mitigation, harder edge caching) isn't justified at this scale.
- **gRPC.** Rejected for the public API. Browser support requires gRPC-Web with extra infrastructure; gain over JSON+HTTP is invisible at our request volume. Reserved as an option for future internal service-to-service calls.
- **Header-based API versioning** (`Accept: application/vnd.todo.v2+json`). Rejected — invisible in operational tooling.
- **Custom error envelope.** Rejected — non-standard, forces client special-casing, no benefit over ProblemDetails.
- **WebSockets for chat instead of SSE.** Rejected — full-duplex complexity for a half-duplex problem. Reconsidered if/when the agent needs to push unsolicited messages outside a user turn.
- **Polling for chat instead of SSE.** Rejected — adds latency users will feel; the pitch's "P95 first-token < 1s" makes polling untenable.

## Compliance & Review

This ADR owns:

- URL/resource model and the v1 endpoint catalogue
- The `api` vs `agent` path split at the ingress
- Canonical status code mapping (incl. 400 vs 422 split)
- RFC 7807 error envelope
- Validation placement (FluentValidation as pipeline behavior)
- Pagination/filter/sort envelope
- Idempotency key semantics
- SSE chat transport contract (event names, payload shapes co-owned with ADR-001)
- The `/internal/*` contract (paths, shapes) that the agent sidecar consumes — including `/internal/messages`, `/internal/conversations/{id}/context`, `/internal/score-nudges`, `/internal/weekly-review`
- API versioning policy
- Cross-cutting middleware ownership
- OpenAPI generation contract

A PR may not, without amending this ADR:

- Introduce a non-RFC-7807 error shape.
- Bypass the MediatR pipeline (e.g. call a service directly from an endpoint).
- Add an endpoint without OpenAPI metadata.
- Switch chat transport off SSE.
- Skip the URL version segment.
- Move the chat SSE endpoint back into the .NET `api`.
- Add a business endpoint under `/internal/*`, or expose `/internal/*` to external callers.
- Expose a new internal endpoint to the `agent` without adding it to the table above first.

A PR adding a new endpoint must:

1. Register it in an existing or new endpoint group extension method.
2. Map DTO → Command/Query and dispatch via `ISender`.
3. Declare `.Produces<T>(...)` and `.ProducesProblem(...)` for every documented status.
4. Apply `RequireUser` (or `RequireOwner` for `/{id}` routes).
5. Include at least one handler unit test and one integration test against `WebApplicationFactory`.
6. Confirm the regenerated OpenAPI spec compiles and the frontend client builds.
