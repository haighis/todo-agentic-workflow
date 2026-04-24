# Implementation Plan — ADR-007: Backend API

**ADR:** [adr-007-backend-api.md](../adr-007-backend-api.md)
**Depends on plans for:** ADR-003 (Architecture Overview — solution layout, projects), ADR-005 (Data Model — entities, DbContext, query filters), ADR-006 (Authentication & Multi-tenancy — cookie auth, `RequireUser` / `RequireOwner` policies)
**Feeds into plans for:** ADR-001 (Conversational Agent — consumes the `/internal/messages` and `/internal/conversations/{id}/context` endpoints, and every `/api/v1/*` endpoint a tool adapter calls; the production SSE handler itself lives in plan-001, not here), ADR-002 (Notifications & Scheduling — consumes notification-preference and scheduled-jobs endpoints), ADR-008 (Frontend Components — consumes the generated TypeScript client built from `swagger.json`)

## Scope recap

Build the ASP.NET Core 8 Minimal-API HTTP surface for Violet: one thin endpoint group per aggregate (`lists`, `todos`, `goals`, `today`, `conversations`, `notification-preferences`, `scheduled-jobs`, `me`, `auth/whoami`), each dispatching MediatR commands/queries through a pipeline that carries validation (FluentValidation), logging, and metrics. Cross-cutting concerns (correlation ID, auth, rate limiting, anti-forgery, exception → RFC 7807 ProblemDetails) live in middleware and pipeline behaviors — never in handlers. Pagination uses the offset envelope with reserved `nextCursor`; unsafe verbs honor `Idempotency-Key`. **The chat SSE endpoint (`POST /api/v1/conversations/{id}/messages`) is hosted by the Python `agent` sidecar** (plan-001), not this service — Traefik routes that path off. This plan owns the SSE wire contract as a spec and a set of contract tests the sidecar must pass. A small `/internal/*` endpoint group (auth-guarded by the `AgentService` scheme from plan-006) exposes message persistence and prompt-context loading for the sidecar to call. OpenAPI is emitted at build time as `swagger.json` so the frontend TS client is generated, not hand-written. Identity, domain persistence, and agent prompt/tool-call semantics are out of scope.

## Deliverables

- `TodoApp.API` project wired with Minimal APIs, MediatR, FluentValidation, Swashbuckle, Serilog, prometheus-net, rate limiter, anti-forgery
- Endpoint group extension methods: `MapAuthEndpoints`, `MapMeEndpoints`, `MapListEndpoints`, `MapTodoEndpoints`, `MapGoalEndpoints`, `MapTodayEndpoints`, `MapConversationEndpoints` (non-SSE reads/creates only), `MapNotificationEndpoints`, `MapScheduledJobEndpoints`, `MapInternalEndpoints` (sidecar-only `/internal/*`), `MapOperationalEndpoints`
- Request/response DTOs per aggregate (plus shared `PagedResult<T>`, `PagingQuery`, `ProblemDetails` extensions)
- MediatR commands, queries, and handlers for every catalogued endpoint
- FluentValidation validators targeting Command/Query records
- `ValidationBehavior`, `LoggingBehavior`, `MetricsBehavior` MediatR pipeline behaviors
- Typed domain/app exceptions (`NotFoundException`, `ValidationException`, `ConflictException`, `ForbiddenException`, `DomainException`) and a single `ExceptionToProblemDetailsHandler` (`IExceptionHandler`)
- `CorrelationIdMiddleware`, `IdempotencyKeyFilter` (endpoint filter), deprecation-header helper
- SSE wire-contract spec (event names, payload shapes, heartbeat cadence) plus a reusable contract-test suite that both the agent sidecar's implementation (plan-001) and future SSE endpoints must pass
- Internal endpoint handlers and DTOs: `PersistMessageCommand`, `GetConversationContextQuery`, with JSON (not ProblemDetails-wrapped) success responses; auth-guarded by the `AgentService` scheme from plan-006
- Rate-limiter policies (global `/api/*` sliding window; separate `internal-sidecar` policy for `/internal/*` keyed on `X-Acting-User-Id`)
- OpenAPI document generation with per-status `.Produces<T>` / `.ProducesProblem`, post-build `swagger.json` artifact
- Integration-test harness using `WebApplicationFactory` plus per-aggregate handler unit tests

## Tasks

### Phase 1 — Host, composition, and observability scaffolding

- [ ] **T1** — Create `TodoApp.API` project referencing `TodoApp.Application` and `TodoApp.Infrastructure`; configure `Program.cs` with `WebApplication.CreateBuilder`, Serilog JSON stdout sink, environment-aware config loading, and a single `app.MapEndpoints()` aggregator that composes all endpoint group extension methods (each added as a no-op stub).
- [ ] **T2** — Register MediatR via `services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<IApplicationMarker>())` and wire `ISender` injection; add an `IApplicationMarker` in `TodoApp.Application` as the assembly anchor. No handlers yet.
- [ ] **T3** — Register FluentValidation via `services.AddValidatorsFromAssemblyContaining<IApplicationMarker>()`; add `ValidationBehavior<TRequest,TResponse>` pipeline behavior that throws `ValidationException(ValidationResult.Errors)` when any validator fails against the MediatR request record.
- [ ] **T4** — Add `LoggingBehavior<TRequest,TResponse>` (logs request name, duration, outcome at Information; exceptions at Error) and `MetricsBehavior<TRequest,TResponse>` (prometheus-net histogram `mediator_request_duration_seconds{request,outcome}`); register both in MediatR pipeline after `ValidationBehavior`.
- [ ] **T5** — Implement `CorrelationIdMiddleware`: read `traceparent` header, generate W3C id if absent, push `traceId` onto Serilog `LogContext`, and echo it on the response. Register as the first middleware after routing.
- [ ] **T6** — Wire `prometheus-net` HTTP metrics (`UseHttpMetrics()` keyed by route template, not raw URL) and expose `/metrics` on the operational pipeline.

### Phase 2 — Error contract, cross-cutting filters, versioning

- [ ] **T7** — Define typed exceptions in `TodoApp.Application.Exceptions`: `NotFoundException(entity,id)`, `ValidationException(IDictionary<string,string[]>)`, `ConflictException`, `ForbiddenException`, and `DomainException` in `TodoApp.Domain`.
- [ ] **T8** — Implement `ExceptionToProblemDetailsHandler : IExceptionHandler` mapping each typed exception to its canonical status (404/422/409/403/500) with RFC 7807 body including `type`, `title`, `status`, `detail`, `instance`, `traceId`; register via `services.AddExceptionHandler<>` and `app.UseExceptionHandler()`. Ensure validation errors emit the `errors` dictionary keyed by field path.
- [ ] **T9** — Add `services.AddProblemDetails()` with a customization that injects `traceId` into every ProblemDetails instance and sets canonical `type` URIs from a shared `ProblemTypes` constant class (`https://docs.todo-app.example/errors/<slug>`).
- [ ] **T10** — Configure ASP.NET Core authentication (cookie scheme from ADR-006) and authorization policies `RequireUser` and `RequireOwner` as named policies; add `app.UseAuthentication()` / `app.UseAuthorization()` in the pipeline.
- [ ] **T11** — Register anti-forgery services and enforce the token on unsafe verbs via an endpoint filter `RequireAntiforgeryFilter` that is attached automatically by the aggregate group helpers in Phase 3.
- [ ] **T12** — Register the built-in rate limiter with a global sliding-window policy `api-global` (100 req/min per `OwnerId`) applied to `/api/*`, plus an `internal-sidecar` policy (200 req/min per `X-Acting-User-Id` — higher because one chat turn can invoke several tool callbacks) applied to `/internal/*`; emit `Retry-After` on rejection and return `429` via the ProblemDetails handler. The stricter chat-messages rate limit lives in the agent sidecar (plan-001), not here.
- [ ] **T13** — Implement `IdempotencyKeyFilter` endpoint filter that, when `Idempotency-Key` is present, computes a SHA-256 hash of the request body, looks up `(OwnerId, key)` in an `IMemoryCache`-backed `IdempotencyStore` (24h sliding TTL), replays the cached response on hash match, throws `ValidationException` (→ 422) on hash mismatch, and caches the fresh response on first success.
- [ ] **T14** — Add `DeprecationHeadersFilter` that, when applied to a route, sets `Deprecation: true` and `Sunset: <RFC 1123>` response headers and increments `deprecated_endpoint_calls_total{route}`; not applied in v1 but exercised by one unit test to lock the behavior.

### Phase 3 — Endpoint-group plumbing, OpenAPI, operational routes

- [ ] **T15** — Create `EndpointGroupExtensions.MapApiV1Group(this IEndpointRouteBuilder app)` that returns a `RouteGroupBuilder` rooted at `/api/v1`, applies `RequireAuthorization("RequireUser")`, attaches `IdempotencyKeyFilter` and `RequireAntiforgeryFilter`, and opts the group into the `api-global` rate-limit policy. Every aggregate group chains off this.
- [ ] **T16** — Configure Swashbuckle / `Microsoft.AspNetCore.OpenApi`: title/version/description, security definition for the cookie scheme, `traceId` extension on `ProblemDetails`, and a schema filter that emits the `PagedResult<T>` envelope (`items`, `page`, `pageSize`, `totalCount`, `nextCursor`). Host Swagger UI at `/swagger`.
- [ ] **T17** — Add a post-build target in `TodoApp.API.csproj` that runs `dotnet swagger tofile --output swagger.json <assembly> v1` so every successful build emits `artifacts/swagger.json`; fail the build on generation error.
- [ ] **T18** — Implement `MapOperationalEndpoints`: unversioned `/health` (liveness), `/health/ready` (DbContext + MediatR ping), `/metrics` (prometheus), plus the Swagger UI mount. Exclude from the auth policy and rate limiter.
- [ ] **T19** — Implement `MapAuthEndpoints`: `POST /auth/login/{provider}` (302 challenge), `GET /signin-{provider}` (callback), `POST /auth/logout` (sign-out + cookie clear). All three live outside `/api/v1`; the first two are anonymous, logout requires `RequireUser`. Endpoints dispatch to ADR-006 auth services, not to MediatR handlers.

### Phase 4 — User, list, todo endpoints

- [ ] **T20** — Implement `MapMeEndpoints`: `GET /api/v1/me` via `GetCurrentUserQuery` returning `UserProfileDto`; `PATCH /api/v1/me` via `UpdateCurrentUserCommand` (display name, time zone) returning 200 with the updated DTO. Include `UpdateCurrentUserValidator` enforcing IANA tz and non-empty display name.
- [ ] **T20a** — Implement `GET /api/v1/auth/whoami` via a trivial query that pulls from `ICurrentUser` + a single `User` lookup and returns `{ id, displayName, ianaTimeZone }`. Required by the Python `agent` sidecar (plan-001) to resolve a session cookie to a user identity. Register under `RequireUser`; no rate-limit override.
- [ ] **T21** — Implement `MapListEndpoints`: `GET /api/v1/lists` (query → `PagedResult<ListDto>`), `POST /api/v1/lists` (201 + `Location`), `GET /api/v1/lists/{id}` (`RequireOwner`), `PATCH /api/v1/lists/{id}`, `DELETE /api/v1/lists/{id}` (204). Each endpoint dispatches its MediatR message, declares `.Produces<T>` / `.ProducesProblem(404|422)`, and maps `NotFoundException` via the global handler.
- [ ] **T22** — Implement todo list/create: `GET /api/v1/todos` with `GetTodosQuery` supporting `status`, `priority`, `listId`, `search`, `dueOn`, `page`, `pageSize`, `sortBy`, `sortDir` — `sortBy` is a server-side enum (unknown → 400 via parse error); response is `PagedResult<TodoItemDto>` with `X-Total-Count` header. `POST /api/v1/todos` via `CreateTodoCommand` returning 201 + `Location: /api/v1/todos/{id}` and `TodoItemDto` body.
- [ ] **T23** — Implement todo retrieve/update/delete: `GET /api/v1/todos/{id}` (`RequireOwner`), `PATCH /api/v1/todos/{id}` via `UpdateTodoCommand` (partial update; DTO fields are `JsonElement?` or `Optional<T>` so unspecified fields are not mutated), `DELETE /api/v1/todos/{id}` (204). Include `UpdateTodoValidator` covering title length, due-date coherence, and priority enum.
- [ ] **T24** — Implement todo state transitions: `POST /api/v1/todos/{id}/complete` via `CompleteTodoCommand` (idempotent success → 200 with updated DTO; already-completed → `DomainException` → 409), and `POST /api/v1/todos/{id}/defer` via `DeferTodoCommand` that increments `DeferralCount` and recomputes `DueDate` per the domain rule.

### Phase 5 — Goals, today, conversations (including SSE)

- [ ] **T25** — Implement `MapGoalEndpoints`: `GET /api/v1/goals` (paged), `POST /api/v1/goals` (201 + `Location`), `GET /api/v1/goals/{id}` returning goal plus decomposed todos, `PATCH /api/v1/goals/{id}`, and `POST /api/v1/goals/{id}/decompose` which dispatches `DecomposeGoalCommand` (handler returns 202-style accepted view or 200 with persisted child todos, per ADR-001's seam).
- [ ] **T26** — Implement `MapTodayEndpoints`: `GET /api/v1/today` via `GetTodayViewQuery` returning `TodayViewDto` composed of overdue, due-today, and agent-suggested todo groupings. Reuses `TodoItemDto`; no pagination (bounded list).
- [ ] **T27** — Implement non-streaming conversation endpoints: `GET /api/v1/conversations` (paged summaries), `POST /api/v1/conversations` (201 + `Location` + `ConversationDto`), `GET /api/v1/conversations/{id}` (`RequireOwner`) returning conversation plus messages. The streaming `POST /api/v1/conversations/{id}/messages` endpoint is **hosted by the `agent` sidecar** (plan-001) — do not implement it in this service; Traefik routes that path away from `api`.
- [ ] **T28** — Author the SSE wire-contract spec as a machine-readable document (`docs/sse-chat-contract.md` + JSON schemas per event type). Event types: `token { delta }`, `tool_call { id, name, arguments }`, `tool_result { id, ok, summary }`, `heartbeat`, `done { messageId }`, `error { code, title }`. Heartbeat cadence = 15s. This is the single source of truth that both the sidecar implementation and the frontend client consume.
- [ ] **T29** — Publish a reusable contract-test fixture `SseChatContractTests` (xUnit + `Microsoft.AspNetCore.Mvc.Testing`-style harness) that, given a base URL, drives a full turn against a mocked OpenRouter and asserts the event order, heartbeat cadence within 15s of silence, and cancellation-on-disconnect behavior. The sidecar (plan-001) runs this fixture as part of its own CI; future alternative SSE endpoints must also pass.

### Phase 5.5 — Internal endpoints for the agent sidecar

- [ ] **T29a** — Implement `MapInternalEndpoints` rooted at `/internal`, guarded by `RequireAuthorization("RequireAgentService")` (policy defined in plan-006). Does not apply `IdempotencyKeyFilter` or the anti-forgery filter; applies the `internal-sidecar` rate-limit policy; `/internal/*` is excluded from OpenAPI emission (internal contract, versioned together with the sidecar).
- [ ] **T29b** — Implement `POST /internal/messages` via `PersistMessageCommand` accepting `{ conversationId, role, body, toolCallsJson?, status }` — loads the `Conversation` and verifies `OwnerId == X-Acting-User-Id` (throws `ForbiddenException` → 403 if not); inserts a `Message` row; returns `{ messageId }`. Include a validator enforcing `role ∈ {user, assistant}` and `status ∈ {Completed, Truncated}`.
- [ ] **T29c** — Implement `GET /internal/conversations/{id}/context` via `GetConversationContextQuery` returning `{ user: { id, displayName, ianaTimeZone }, today: TodaySummaryDto, messages: [{ role, body, toolCallsJson? } × last N] }`. Same `OwnerId == X-Acting-User-Id` check. `N` capped at 50 (overridable by `?limit=` query param, clamped).
- [ ] **T29d** — Implement `POST /internal/score-nudges` and `POST /internal/weekly-review` as outbound-facing HTTP shapes; the actual work is performed by the agent sidecar, and these .NET endpoints are the *commit* side — they accept the sidecar's computed output (nudge reasons, review payload) and persist it to `TodoItem.LastNudgeReason` and to a `Conversation` of `Type = WeeklyReview` respectively. Both require `AgentService` auth and both reject cross-user attempts.
- [ ] **T29e** — Integration test: `/internal/*` returns 401 when called with a Cookie (no bearer) and 401 when called with an invalid bearer; returns 403 when the bearer is valid but `X-Acting-User-Id` is missing. No ProblemDetails body on internal responses — plain JSON error shapes `{ code, message }` (declared in T29a).

### Phase 6 — Notifications, scheduled jobs, test harness, compliance

- [ ] **T30** — Implement `MapNotificationEndpoints`: `GET /api/v1/notification-preferences` via `GetNotificationPreferencesQuery`, `PUT /api/v1/notification-preferences` via `ReplaceNotificationPreferencesCommand` (full replacement semantics), and `POST /api/v1/notification-preferences/channels/{channel}/test` via `SendTestNotificationCommand` (`channel` is a route-constrained enum; unknown → 400).
- [ ] **T31** — Implement `MapScheduledJobEndpoints`: `GET /api/v1/scheduled-jobs` (paged) via `GetScheduledJobsQuery`, and `DELETE /api/v1/scheduled-jobs/{id}` via `CancelScheduledJobCommand` (`RequireOwner`, 204 on success, 404 if unknown or already-cancelled surfaces as `NotFoundException`).
- [ ] **T32** — Stand up the integration-test harness: `TodoApp.API.Tests` project using `WebApplicationFactory<Program>` with a test authentication scheme that injects a configurable `OwnerId`, an in-memory SQLite DbContext, and the `FakeAgentStreamDispatcher`. Provide per-aggregate smoke tests that assert status code, ProblemDetails on failure, and OpenAPI metadata matches declared `.Produces<T>`.
- [ ] **T33** — Add contract tests that lock the ADR invariants: every `/api/v1/*` endpoint (enumerated via `EndpointDataSource`) returns `application/problem+json` on 4xx, carries `traceId`, and declares both a success `Produces<T>` and at least one `ProducesProblem`; the pagination envelope exposes `nextCursor`; the SSE endpoint emits a heartbeat within 15s against a stalled fake dispatcher.
- [ ] **T34** — Add a build-time OpenAPI validation step: a small xUnit test loads the generated `swagger.json` via `Microsoft.OpenApi.Readers` and asserts zero parse diagnostics, so drift or malformed metadata fails CI before the frontend client build sees it.

## Done when

- [ ] All tasks above complete
- [ ] ADR's Compliance & Review rules hold (no non-RFC-7807 errors on `/api/v1/*`, no bypass of MediatR pipeline, every public endpoint has OpenAPI metadata, SSE chat endpoint is NOT implemented here, every business endpoint sits under `/api/v1`, `/internal/*` is excluded from OpenAPI and Cookie auth)
- [ ] `dotnet build` emits `artifacts/swagger.json` and `Microsoft.OpenApi.Readers` validates it with zero diagnostics
- [ ] Every 4xx response on `/api/v1/*` is `application/problem+json` with `traceId` and canonical `type` URI; 400 vs 422 split is enforced by the exception-to-ProblemDetails tests
- [ ] Every endpoint in the ADR catalogue is registered, policy-gated per the Auth column (`RequireUser`, `RequireOwner`, or `RequireAgentService` for `/internal/*`), and covered by at least one handler unit test plus one `WebApplicationFactory` integration test
- [ ] The SSE wire-contract spec (`docs/sse-chat-contract.md` + JSON schemas) exists and the `SseChatContractTests` fixture is publishable as a NuGet-less source drop for the sidecar to consume; the test fails against a deliberately non-conforming stub and passes against a conforming one
- [ ] `/internal/*` rejects Cookie auth and `/api/v1/*` rejects the `AgentService` scheme — both crossings → 401
- [ ] `/internal/messages` and `/internal/conversations/{id}/context` enforce `Conversation.OwnerId == X-Acting-User-Id` and reject cross-user attempts with 403
- [ ] Rate-limit policies reject over-quota callers with 429 + `Retry-After`; `/internal/*` uses its own policy keyed on `X-Acting-User-Id`
- [ ] `Idempotency-Key` replays return the cached response on hash match and 422 on hash mismatch; TTL is 24h
