# Implementation Plan — ADR-009: Testing & Quality

**ADR:** [adr-009-testing-and-quality.md](../adr-009-testing-and-quality.md)
**Depends on plans for:** 003 (Architecture Overview — scaffolds the three test runners [`xUnit`, `pytest`, `Vitest`] and the three CI workflows this plan layers policies onto)
**Feeds into plans for:** 001, 002, 004, 005, 006, 007, 008 (every feature plan's test tasks consume the factories, contract-test pattern, and CI rules this plan lays down)

## Scope recap

Land the shared testing vocabulary, scaffolding, and CI wiring that every feature plan assumes. This plan is *plumbing*: factories per stack, a reference contract-test pattern, shared WireMock/respx/MSW setups, mutation testing jobs, the flake + speed + environment rules turned into CI. No feature-specific tests land here — those stay in their respective plans. When this plan is done, writing a new test is "call `factories.user()` and assert."

## Deliverables

- `tests/README.md` at repo root — one-page quick-ref to ADR-009's rules (tier definitions, framework table, flake policy, speed budgets)
- `tests/invariants.md` — index mapping each ADR's *Compliance & Review* line items to named test methods (starts empty; feature plans append)
- `src/backend/Violet.Testing/` — shared .NET test-support library: `Bogus` factories for every aggregate, `TestClock`, `WireMockServerFixture`, `FakeCurrentUser`, common `FluentAssertions` extensions
- `src/agent/tests/factories/` — Python factories mirroring the .NET set (uses `faker` + dataclass-based factories)
- `src/frontend/app/src/test-support/` — frontend factories + MSW handler presets + Playwright auth-cookie fixture
- `.github/workflows/ci-e2e.yml` — Playwright against docker-compose; triggered on push to `main`, nightly, and `workflow_dispatch`
- `.github/workflows/ci-mutation.yml` — nightly Stryker.NET + mutmut + StrykerJS with per-surface thresholds (Domain, agent app, frontend stores) at 70%
- `.github/workflows/ci-synthetic-staging.yml` — hourly Playwright smoke against staging
- Flake budget + speed-budget monitoring: each test workflow emits a `tests_duration_seconds{tier,stack}` gauge to Prometheus; Grafana panel on the dev dashboard
- `docs/runbooks/flaky-test-triage.md` — the 1-hour-skip + 1-sprint-fix-or-delete procedure from ADR-009
- `SseChatContractTests` reference package published from `api` (landed in plan-007) with this plan wiring `agent` to consume it (contract-test pattern proof-of-concept — the pattern every future cross-service boundary follows)

## Tasks

### Phase 1 — Shared rules surfaced as docs and conventions

- [ ] **T1** — Write `tests/README.md` at repo root: one page distilling ADR-009 into a decision tree ("I want to test X → tier → framework → factory → assertion style"). Linked from each stack's `CONTRIBUTING.md`.
- [ ] **T2** — Create empty `tests/invariants.md` with one section per ADR (001–009), each with the `Compliance & Review` bullets copied in and a table column for "test method name" (feature plans fill this as they land). Add a CI check that every line under *Compliance & Review* in any ADR has a row in this file.
- [ ] **T3** — Author `docs/runbooks/flaky-test-triage.md`: the skip-within-an-hour procedure, the issue template, the one-sprint delete-or-fix clock, and the escalation path if a skipped test is still skipped at the next sprint boundary.

### Phase 2 — .NET test-support library

- [ ] **T4** — Create `src/backend/Violet.Testing/Violet.Testing.csproj` referenced by every other test csproj. Package refs: `Bogus`, `FluentAssertions`, `WireMock.Net`, `Testcontainers`, `Microsoft.AspNetCore.Mvc.Testing`. Target `net8.0`, `IsPackable=false`.
- [ ] **T5** — Implement `Factories.User`, `Factories.List`, `Factories.Todo`, `Factories.Goal`, `Factories.Conversation`, `Factories.Message`, `Factories.NotificationPreference` as static `Bogus.Faker<T>` instances seeded from `hash(TestContext.CurrentContext.Test.FullName)` so reruns of a failed test reproduce bit-identical data.
- [ ] **T6** — Implement `FakeCurrentUser : ICurrentUser` and `FakeCurrentUserScope` (scoped-service swap in `WebApplicationFactory`) so integration tests can act as User A or User B in three lines.
- [ ] **T7** — Implement `TestClock : IClock` (a named `IClock` service the rest of the app uses for `DateTimeOffset.UtcNow`). `TestClock.Advance(TimeSpan)` makes time assertions deterministic. Replaces every `DateTimeOffset.UtcNow` call site in Domain/Application code via DI.
- [ ] **T8** — Implement `WireMockServerFixture` (xUnit `IAsyncLifetime`) that boots a WireMock.Net instance per test class on an ephemeral port and writes the mapping URLs into the tested service's `appsettings.Test.json` overrides.
- [ ] **T9** — Implement `TwoUserFixture` — a precomposed fixture yielding `(alice, bob)` with independent data via `Factories`; every cross-user isolation test in plans 005/006/007 starts from this. Replaces the per-plan one-off fixtures those plans drafted.

### Phase 3 — Python test-support for the agent sidecar

- [ ] **T10** — Create `src/agent/tests/factories/` with one module per aggregate mirroring the .NET factory surface (`user()`, `list()`, `todo()`, `goal()`, `conversation()`, `message()`). Uses `faker` seeded off `pytest`'s current-node-id for deterministic reproduction.
- [ ] **T11** — Implement `src/agent/tests/conftest.py` providing `cookie_forwarding_client`, `internal_client_stub` (respx-backed), and `openrouter_stub` (respx-backed responding with scripted token streams). Every agent test starts from these.
- [ ] **T12** — Implement `src/agent/tests/contract/` housing the `SseChatContractTests` suite (the fixture published by plan-007 in `api`). Runs as a pytest job against the live `agent` via `httpx.AsyncClient` to `http://localhost:8080`; the .NET-side is replaced by a FastAPI stub that mounts ProblemDetails + `/internal/*` + `/api/v1/auth/whoami`. Green = sidecar honors the .NET contract without a real .NET instance.

### Phase 4 — Frontend test-support

- [ ] **T13** — Create `src/frontend/app/src/test-support/factories.ts` mirroring the server factories (same shapes, `@faker-js/faker` seeded off `expect.getState().currentTestName`) so Vue tests can build DTOs without copy-paste.
- [ ] **T14** — Create `src/frontend/app/src/test-support/msw-handlers.ts` with one handler per `/api/v1/*` endpoint returning factory-generated data; importable à la carte into Vitest tests via `server.use(...)`.
- [ ] **T15** — Create `src/frontend/app/tests/e2e/fixtures/auth.ts` — Playwright fixture that seeds a signed-in session by POSTing to a test-only backend endpoint; used by every E2E test so sign-in isn't re-tested in every flow.
- [ ] **T16** — Create `src/frontend/app/tests/e2e/fixtures/openrouter.ts` — Playwright network-route interceptor that responds to the agent's OpenRouter calls with scripted token streams, so E2E tests don't burn live LLM credits.

### Phase 5 — Mutation testing + CI workflows

- [ ] **T17** — Add `.config/dotnet-tools.json` pinning `dotnet-stryker`; add `src/backend/stryker-config.json` targeting `Violet.Domain` and `Violet.Application`, threshold 70%.
- [ ] **T18** — Add `src/agent/pyproject.toml [tool.mutmut]` config targeting `src/agent/app/` (excluding `src/agent/vendor/`), threshold 70%.
- [ ] **T19** — Add `src/frontend/app/stryker.conf.json` targeting `src/stores/` and `src/composables/`, threshold 70%.
- [ ] **T20** — Author `.github/workflows/ci-mutation.yml`: cron nightly + `workflow_dispatch`; three parallel jobs (dotnet-stryker, mutmut, stryker-js); upload HTML reports as artifacts; fail on threshold miss but do not block PRs.
- [ ] **T21** — Author `.github/workflows/ci-e2e.yml`: boot `deploy/docker/docker-compose.yml`, wait for `api:8080/health/ready` + `agent:8080/health/ready` + `web:80/`, run `npx playwright test`, upload trace + video on failure, 14-day retention (90 days on failure).
- [ ] **T22** — Author `.github/workflows/ci-synthetic-staging.yml`: hourly cron hitting the staging `app.violet.example` + `api.violet.example` endpoints with a Playwright smoke flow (sign-in → chat → todo); alert via PagerDuty webhook on failure.

### Phase 6 — Enforcement + observability

- [ ] **T23** — Add a Roslyn analyzer rule (or an xunit-analyzers config) that flags any `DateTimeOffset.UtcNow`, `DateTime.UtcNow`, `DateTime.Now`, or `Task.Delay(...)` in Domain/Application assemblies — forces dependency on `IClock`. Unit test the analyzer against a fixture.
- [ ] **T24** — Add a `ruff` custom rule or a `pytest` collection hook that rejects ad-hoc `User(...)`-style literals in agent tests, steering contributors to `factories.user()`.
- [ ] **T25** — Add a CI job step per test workflow that emits `tests_duration_seconds{tier,stack}` to the Prometheus pushgateway; add a Grafana panel tracking 80%-of-budget warnings.
- [ ] **T26** — Add a CI job step that scans test files for `[Skip]` / `pytest.mark.skip` / `test.skip` and fails if any lacks a linked issue number (`#NNN`) in the skip reason.
- [ ] **T27** — Add a CI job step that verifies `tests/invariants.md` has a test-method row for every bullet under *Compliance & Review* in every ADR; missing row → red build with a helpful "add the test or amend the ADR" message.

## Done when

- [ ] All tasks above complete.
- [ ] ADR-009's Compliance & Review rules hold: zero retry policies anywhere in CI, factories in use on every test, `[Skip]` calls are all issue-linked, per-suite speed budgets are emitted as metrics.
- [ ] A new test on any stack can be written in under 5 minutes using the factories + fixtures (informal dev-experience gate; measured by a spot check on the first feature-plan PR that lands after this plan).
- [ ] `SseChatContractTests` runs green on `ci-agent.yml` against the sidecar talking to a FastAPI stub of `api` — proving the contract-test producer/consumer pattern end-to-end before any other cross-service contract is added.
- [ ] Mutation testing runs nightly and produces an HTML report per surface; the first baseline run establishes an initial score per surface (not yet at 70%, but tracked).
- [ ] `tests/invariants.md` has an entry for every *Compliance & Review* bullet across all ADRs; CI enforces it on every change to an ADR.
- [ ] Grafana dashboard shows a panel for test-suite durations across the three PR-blocking workflows; 80%-of-budget alerts fire (to the dev channel, not PagerDuty).
