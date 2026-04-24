# ADR-009: Testing & Quality

**Status:** Accepted
**Date:** 2026-04-20

## Context

Every ADR in this package carries its own *Compliance & Review* list — "a PR may not ship without an integration test asserting X," "the query filter must be proved by a cross-user test," and so on. That distribution is good: tests live next to the decisions they prove.

What's missing is the *shared vocabulary and guardrails* that make those per-plan test lists hang together as one quality posture:

- What counts as a *unit* test versus an *integration* test versus an *E2E* test? Several plans use the words differently.
- When does CI fail, and who decides to skip a flaky test?
- How is test data seeded in one stack vs another? Do we share factories or reinvent them?
- When Plan-007 says "the sidecar must pass `SseChatContractTests`" (plan-001 honoring a plan-007 contract), what's the pattern? Is that a one-off, or the shape we use for every cross-service boundary?
- What's the "done" bar when an ADR says "prove the invariant"?

Without this ADR, each plan answers those questions independently. With it, the answers are one place, each plan references here, and drift shows up in code review rather than three sprints later when two teams argue about what "integration test" means.

This is a cross-cutting concern. It owns *how* we test; every other ADR still owns *what specifically* must be tested to honor its rules.

Supports all feature areas (A–F) and every success criterion in [`features.md`](features.md) — especially criterion 5, "zero cross-user data leaks across the test suite."

## Decision

### Test tiers

Four tiers. Each test lives in exactly one.

| Tier | Scope | Process / I/O | Runs in | Owner |
|------|-------|---------------|---------|-------|
| **Unit** | A single class or pure function. No framework. | None — no DB, no HTTP, no filesystem, no wall-clock time. Mocks are discouraged; prefer constructing the subject with test doubles as plain records. | `dotnet test` / `pytest` / `vitest`, under 5 s for the full suite locally | The plan owning the code |
| **Integration** | Multiple classes wired through the DI/app container, with real infrastructure (SQLite file DB, `httpx` TestClient, `WebApplicationFactory`). | Real in-process I/O; external services stubbed by WireMock/respx/MSW. | Same CI job as unit, under 60 s locally, under 3 min CI | The plan owning the code |
| **Contract** | One service's advertised interface, verified by a reusable fixture the *producer* publishes and the *consumer* runs. | Real HTTP between stub and service-under-test. | Both producer's CI (against a reference stub) and consumer's CI (against its real implementation) | The producer of the API |
| **E2E** | The browser, hitting the full stack (.NET API + Python agent + DB + OpenRouter stub). | Real network across services; LLM and notification vendors stubbed. | Playwright, under 10 min CI | Plan-008 (for now) |

A PR must not promote a test between tiers to "make it green" — move it up only when the coverage it provides genuinely requires the larger scope.

### Frameworks per stack

| Stack | Unit + Integration | Contract helpers | E2E |
|-------|-------------------|-------------------|-----|
| .NET (`api`) | xUnit + `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) + `FluentAssertions` | `WireMock.Net` for HTTP stubs; `Testcontainers` for PostgreSQL-on-demand when we migrate off SQLite | — |
| Python (`agent`) | `pytest` + `pytest-asyncio` + `respx` (mock `httpx`) + `pytest-httpserver` for inbound SSE | `pytest-httpserver` as the reference stub | — |
| Frontend (`src/frontend/app`) | `Vitest` + `@vue/test-utils` + `@testing-library/vue` + `msw` (request mocking) | — | `Playwright` + `@axe-core/playwright` |

The choice of a test framework for a new stack must amend this table, not invent alongside it.

### Test data — factories, never shared fixtures

- **Every test creates its own data.** No shared database seeded by a conftest and reused across tests. Shared seeds are the single biggest source of flaky tests.
- **Factories, not fixtures.** `Bogus` (.NET), `faker` + a small `factories/` module (Python), `@faker-js/faker` (frontend). A factory produces one well-formed, randomized instance per call; tests override only the fields they care about.
- **IDs are deterministic within a test.** Each test seeds the factory RNG with `hash(test_name)` so failures reproduce verbatim. CI logs include the seed on failure.
- **Cross-user data scenarios are first-class.** Every stack has a `factories.user(name="alice")` / `factories.user(name="bob")` shorthand that yields two fully-independent users with their own todos, so a test reading "alice creates; bob fails to read" is three lines, not thirty.
- **No test touches a shared directory** (SQLite file, log file). Each test opens its own connection/temp-dir; everything is cleaned up on exit.

### Contract tests — the producer publishes, the consumer runs

Any time an ADR puts a hard boundary between two components (e.g., ADR-007's SSE envelope consumed by ADR-001's sidecar), the producer publishes a **contract-test fixture** and the consumer runs it.

- The fixture is a testable library, not a document. It boots a test harness parametrized on a base URL and asserts the advertised behavior.
- The *producer* (the ADR that owns the contract) publishes the fixture as a package/module in its own repo tree.
- The *consumer* adds a single CI job that runs the fixture against its implementation. Green = consumer still honors the contract.
- Breaking the contract means updating the fixture *and* the consumer in the same PR. If you can't, the contract has changed and the producing ADR needs amendment first.

Examples already called out in plans:

- [ADR-007](adr-007-backend-api.md) publishes `SseChatContractTests`; [ADR-001](adr-001-conversational-agent.md)'s sidecar runs it.
- [ADR-006](adr-006-authentication-and-multi-tenancy.md) publishes a `/api/v1/auth/whoami` shape contract test; the sidecar runs it.

The same pattern applies to every future cross-service boundary.

### Coverage — prove invariants, not lines

- **No line-coverage threshold.** Line coverage is gamed; it reports little about quality. A 95%-covered handler with zero invariant tests is worse than a 60%-covered handler with a targeted proof of each owner's rule.
- **Mutation testing on the Domain layer.** `Stryker.NET` (.NET Domain + Application), `mutmut` (Python `src/agent/app/`), `StrykerJS` (frontend Pinia stores and composables). Mutation score ≥ **70%** on each of those three surfaces. Infrastructure, endpoints, and SFCs are exempt — the mutation test there is noisy and slow.
- **Every ADR invariant has a proof test.** Every line under *Compliance & Review* that says "a PR must have X test" is a line-item on the ADR's plan's *Done when*, and is enumerated in a `tests/invariants.md` per repo so a reviewer can map "this rule ↔ that test name" in under a minute.
- **Every bug fix lands with the failing test that proved the regression.** Not "added tests in general" — *the* specific test that would fail against the unfixed code.

### Flake policy — zero retry, zero toleration

- **No `--retry-on-failure`, no `retries: 2` in CI.** A test that fails intermittently is *broken*, not slow. Retries hide real bugs behind noise.
- **First flake = `[Fact(Skip = "flaky: #NNN")]` within the hour, issue opened with a reproduction or a best-effort trace, fix or delete within one sprint.** An unskipped, untracked flake is a CI outage and blocks merge.
- **Load tests are separate.** Performance tests (Plan-001's 10-concurrent-stream smoke) run on a dedicated nightly job that's *allowed* to report-only on the concurrent run; they don't gate PRs.
- **Playwright trace-on-failure is mandatory.** Every E2E failure uploads the trace so debugging doesn't depend on reproducing locally.

### Speed budgets — split when a suite blows its budget

| Suite | Local budget | CI budget |
|-------|--------------|-----------|
| Unit (any stack) | 5 s | 30 s |
| Integration (any stack) | 60 s | 3 min |
| E2E (Playwright) | — | 10 min |
| Mutation testing (per surface) | — | 20 min (nightly, not PR-blocking) |

Each CI job emits a duration gauge. When a suite crosses 80% of its budget, we split it — by aggregate, feature area, or tier — rather than raising the ceiling. Slow tests are tests nobody runs.

### Environments

- **`Development`** — local dev; in-memory or SQLite file; stubbed providers; Playwright hits `http://localhost:*`.
- **`Test`** — CI; `WebApplicationFactory`/`TestClient`/`vite preview`; all external vendors are WireMock/respx/MSW stubs; secrets are fake values.
- **`Staging`** — real k8s cluster, real OpenRouter (dedicated quota), test SendGrid/Slack/Twilio sandboxes, a synthetic-user Playwright job runs hourly against it.
- **`Production`** — never targeted by the test suite.

The env switch is a single `ASPNETCORE_ENVIRONMENT` / `AGENT_ENV` / `VITE_MODE` knob. Tests never read real secrets; if a test requires one, it's wrong.

### CI layout (one workflow per stack, gated by shared rules)

| Workflow | Tiers | Triggers |
|----------|-------|----------|
| `ci-backend.yml` | unit, integration, contract-producer | push, PR |
| `ci-agent.yml` | unit, integration, contract-consumer (runs `SseChatContractTests` against a mocked OpenRouter + mock .NET internal) | push, PR |
| `ci-frontend.yml` | unit (Vitest), MSW-backed integration, build | push, PR |
| `ci-e2e.yml` | Playwright against the docker-compose stack | push to `main`, nightly, on-demand via `workflow_dispatch` |
| `ci-mutation.yml` | Stryker / mutmut / StrykerJS per stack | nightly only |
| `ci-synthetic-staging.yml` | Playwright against staging | hourly |

All workflows are wired through Plan-009 (below).

## Rationale

- **Distributed tests + shared rules** is the compromise that keeps tests close to the code they prove while preventing drift. Centralizing tests ("one test directory to rule them all") breaks per-feature cohesion; duplicating rules per plan produces the inconsistency this ADR exists to prevent.
- **Factories over fixtures** because the #1 cause of test-suite bit-rot in every greenfield codebase is a shared seed someone mutates for "just one test" and then the whole suite becomes unreliable.
- **Mutation testing beats line coverage** because line coverage measures what *executed*, not what was *asserted*. A 90%-covered handler with no assertions is a test theater prop.
- **Zero retry** because retries are a local optimum that kills global quality. Two percent flake rate × twenty tests in a suite = 33% of runs are noisy. We'd rather ship slower with green tests than ship faster with caveated ones.
- **Contract tests as libraries** because "the producer writes the test" moves the specification source-of-truth into executable code. The consumer can't accidentally drift because their CI breaks first.
- **Speed budgets** because testing discipline dies the moment the suite takes long enough that developers stop running it locally.

## Consequences

### Positive

- Every ADR's compliance rule ↔ one named test ↔ one line in `tests/invariants.md`. A reviewer can verify a rule in under a minute.
- New contributors learn the testing rules in one read of one ADR, not eight.
- Flake is rare and surfaced; CI signal matches real quality.
- Contract drift between `api` and `agent` becomes a red CI line, not a production incident.

### Negative

- **Mutation testing is expensive.** A nightly mutation run can take 20–40 minutes per surface. Accepted — nightly, not PR-blocking.
- **Factories require a small per-stack investment** (three modules) before any test is written. Paid back within the first ten tests per stack.
- **Zero-retry is intolerant.** An unstable network causes red CI. Accepted — fix the root cause (flaky network call via respx, time dependency via a test clock) rather than paper over it.
- **Contract-test-as-fixture** adds a small per-boundary engineering cost. Cheaper than a production incident; cheaper than the time two teams would otherwise spend arguing about who broke what.
- **Playwright traces consume storage.** CI artifact retention is 14 days; failed-traces-only retention is 90 days. Budgeted.

## Alternatives Considered

- **No testing ADR (status quo, distributed).** Rejected — the eight existing plans already drift on "integration test" vs "end-to-end test" wording and on factory patterns. Without this ADR, every new plan re-litigates.
- **One giant `tests/` directory for the whole repo.** Rejected — breaks per-feature cohesion; review comments can't find the test for the code they're reviewing.
- **Line coverage gate (e.g., 80%).** Rejected — gameable, provides false assurance, and pressures contributors to write low-signal tests. Mutation testing on Domain is the targeted replacement.
- **Accept up to 1% flake (two retries).** Rejected — flake is an asymptote, not a floor. Every "small" retry policy grows over time.
- **Contract tests as OpenAPI schema validation only.** Rejected — OpenAPI catches shape drift; it can't catch semantic drift ("heartbeat fires within 15s" or "disconnect cancels the outbound LLM call").
- **Postman / REST Client-style collections.** Rejected — not version-controlled with code, not executable in CI without extra infrastructure, not reviewable by a code reviewer.
- **Snapshot tests as the primary assertion style.** Rejected — snapshots rot; snapshot-only suites approve whatever the code does, including regressions.

## Compliance & Review

This ADR owns:

- The test tier vocabulary (unit / integration / contract / E2E) and when each applies.
- The per-stack framework choices listed in the table above.
- The factories-not-fixtures rule and the deterministic-seed convention.
- The flake policy (zero retry, one-hour skip-and-issue, one-sprint fix-or-delete).
- The speed budgets per suite and the "split when over 80%" rule.
- The contract-test producer/consumer pattern.
- The `tests/invariants.md` convention mapping ADR rules to test names.
- Mutation-testing thresholds (70% on Domain / agent app / frontend stores).
- The CI workflow layout (one workflow per stack + `ci-e2e.yml` + `ci-mutation.yml` + `ci-synthetic-staging.yml`).
- The `Development` / `Test` / `Staging` / `Production` environment switch and the rule that tests never read real secrets.

It does **not** own:

- The specific tests each ADR requires (each ADR's Compliance & Review list still owns that).
- The Vue or .NET or Python coding conventions — those live in the respective plans/ADRs.
- The observability stack (ADR-003).

A PR may not, without amending this ADR:

- Add a new test framework to a stack.
- Introduce a retry-on-failure policy in CI.
- Add a shared in-database fixture reused across tests.
- Add a contract without a reusable test fixture the consumer can run.
- Skip a test (`[Skip=…]`, `pytest.mark.skip`, `test.skip`) without an open issue link.
- Introduce a line-coverage gate in addition to or in place of mutation testing.

A PR adding a new cross-service boundary must:

1. Add a contract-test fixture in the producer's plan.
2. Wire the consumer's CI to run it.
3. Add one invariant line to the producer's ADR naming the behavior the fixture proves.

A PR adding a new test must:

1. Place it in exactly one tier.
2. Use the stack's declared factory/faker module — no ad-hoc `var user = new User { ... }` literals.
3. Not assert wall-clock time directly; use the stack's test clock.
4. Pass under the tier's local-budget ceiling on the author's machine.
