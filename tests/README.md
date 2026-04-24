# Testing — the short version

Full rules in [`Design/adr-009-testing-and-quality.md`](../Design/adr-009-testing-and-quality.md). Use this page as the everyday cheat sheet.

## Decide the tier first

| You want to… | Tier | Tool |
|---|---|---|
| Prove a pure function or a single class's rule | **Unit** | xUnit / pytest / Vitest |
| Prove multiple classes wired through DI with a real DbContext or HTTP | **Integration** | `WebApplicationFactory` / `TestClient` / MSW-backed Vitest |
| Prove one service honors another's published contract | **Contract** | Producer publishes a fixture; consumer runs it |
| Prove a user flow end-to-end through the browser | **E2E** | Playwright |

Choose the smallest tier that actually proves the thing. Don't promote a test to make it green.

## How to run tests locally

All commands from the **repository root** unless `cd` is shown.

| Tier / stack | Command |
|---|---|
| .NET (xUnit, all projects in solution) | `dotnet test src/backend/Violet.sln` |
| Agent (pytest) | `cd src/agent` → `uv sync` → `uv run pytest` |
| Vue (Vitest) | `cd src/frontend/app` → `npm ci` → `npm run test` |
| Vue (Playwright E2E) | `cd src/frontend/app` → `npx playwright install` (first time) → `npm run test:e2e` (runs `build` + tests; config in `playwright.config.ts`, specs under `tests/e2e/`) |

CI: `.github/workflows/ci-backend.yml` (with `global.json` for the SDK), `ci-agent.yml`, `ci-frontend.yml`.

## Speed budgets

- Unit — 5 s local, 30 s CI (all tests, not each).
- Integration — 60 s local, 3 min CI.
- E2E — 10 min CI.

A suite at >80% of budget gets split. Raising the ceiling is not allowed.

## Flake = broken

- No retries in CI. Ever.
- First flake: skip within the hour (`[Fact(Skip = "flaky: #NNN")]` / `pytest.mark.skip(reason="flaky: #NNN")` / `test.skip('flaky: #NNN')`), open an issue, fix or delete by next sprint boundary.
- Runbook: [`docs/runbooks/flaky-test-triage.md`](../docs/runbooks/flaky-test-triage.md).

## Test data — factories, not fixtures

- Each stack has `factories/` — never hand-build a `User` or `Todo`.
- Factories are seeded off the current test name so failures reproduce deterministically.
- Two-user scenarios use `TwoUserFixture` / `two_users()` — alice and bob, independent data, ready to assert across.
- No shared database, no shared state between tests.

## Clock, HTTP, LLM — inject, don't touch

- Time: inject `IClock` / `clock` fixture — never call `DateTimeOffset.UtcNow` in Domain code (Roslyn analyzer will fail you).
- HTTP out: `httpx` is mocked with `respx`; .NET outbound is mocked with `WireMock.Net`; frontend uses `msw`.
- LLM: Playwright intercepts agent's OpenRouter calls; pytest uses `respx` with scripted token streams. Real LLM credits are for staging only.

## Mutation testing (nightly, not PR-gating)

70% score on the three surfaces that carry most of the invariants:

- .NET: `Violet.Domain` + `Violet.Application`
- Python: `src/agent/app/` (excluding vendored harness)
- Frontend: `src/frontend/app/src/stores/` + `src/frontend/app/src/composables/` (the second `src/` is the Vue project's internal source folder)

Infrastructure and presentational components are exempt.

## Contract tests — producer/consumer

If you're crossing a service boundary (api ↔ agent, frontend ↔ api), the **producer** publishes a reusable test fixture and the **consumer** runs it in CI against its real implementation. Breaking the contract means updating the fixture *and* the consumer in the same PR. If you can't, the contract changed — the producing ADR needs amendment first.

## Invariants map

Every "A PR must have X test" bullet under an ADR's *Compliance & Review* section has a row in [`tests/invariants.md`](invariants.md) linking the rule to a named test method. CI fails if a rule lacks a row. Keep the map honest as rules land.

## Common pitfalls

1. Asserting on `DateTimeOffset.UtcNow` — use `TestClock.Advance(...)` and `clock.now()` in tests.
2. Sharing a SQLite file across tests — each test opens its own connection; close on exit.
3. Copy-pasting DTO literals — use the factory; add a field to the factory if needed.
4. A test that works locally and fails in CI — usually a time zone or clock issue. Fix via `TestClock`, don't "add a retry."
5. Passing when the code is broken — you wrote an assertion on what is, not what should be. Write the assertion first, watch it fail, then fix the code.
