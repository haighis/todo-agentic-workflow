# Sprint Backlog — Violet

The canonical rollup for delivering the eight ADRs in [`Design/`](../). Each ADR has a per-plan document in this folder; the tables below pull those plans into an execution order.

- **Source of truth for tasks:** the per-plan documents. Check a box *there*; this doc links to them.
- **Source of truth for scope:** the ADRs. Anything not in an ADR doesn't belong in a plan; anything in an ADR must land through a plan.
- **Pitch → features → ADR → plan → task** is the only permitted flow. Skip a layer, and we rebuild the wrong thing.

> **2026-04-20 revision** — the agent now ships as a **Python sidecar** (FastAPI + a vendored Apache-2.0 agentic harness) calling **OpenRouter** (default chat model `moonshotai/kimi-k2.5` / Moonshot Kimi 2.5) per the amended [ADR-001](../adr-001-conversational-agent.md). ADR-003, 006, and 007 absorbed the service split; this backlog now includes a Python track in parallel with the .NET backend track.

> **2026-04-22 Sprint 6 update** — container views now call **`PagedResult`-aware** list endpoints; **`GoalView`** + **`goals`** store/sidebar landed; **`ReviewView`** consumes conversation summaries then detail; Playwright runs **axe** on public routes plus **mocked signed-in shell** routes; **FilterBar / inbox / detail panel**, **weekly review wizard**, **settings + 404 + login error** routes, and **visual baselines** (snapshots; still **skipped in CI** until Linux baselines) are in tree. See Sprint 6 detail below for what is still open.

---

## Progress (as of 2026-04-22)

| Sprint | Status | What's in |
|---|---|---|
| **Sprint 0 · Foundation** | ✅ done | Repo scaffolds + all 3 stacks boot, CI, testing rules |
| **Sprint 1 · Persistence / Visual / Platform** | ✅ done | Plan 005 full; Plan 004 Phases 1–2; Plan 003 Phases 4–6; Plan 009 Phases 2–4 |
| **Sprint 2 · Identity / Visual composites** | ✅ done | Plan 006 full (OAuth, cookie, `AgentService` scheme, `/internal/*`, 16 tests); Plan 004 Phases 3–4 (18 Vue components, +46 tests) |
| **Sprint 3 · HTTP contract / Shells** | ✅ done | Plan 007 full (40-endpoint catalogue, ProblemDetails, MediatR pipeline, OpenAPI, `SseChatContractTests` fixture, +51 tests); Plan 004 Phase 5 (shells, TabBar, TweaksPanel, showcase, semantic-HTML audit) |
| **Sprint 4 · Agent / Notifications backend / FE plumbing** | ✅ done | Plan 001 full Python agent (harness, OpenRouter, 14 tools, SSE); Plan 002 Phases 1–3 (channel abstraction, SendGrid/Slack/Twilio dispatchers, Hangfire); Plan 008 Phases 1–2 (API client, 5 Pinia stores, composables, auth guard) |
| **Sprint 5 · Notifications webhooks / FE leaves + shell** | ✅ done | Plan 002 Phases 4–5 (4 webhook endpoints, phone verification, Slack OAuth callback, unsubscribe POST + HTML page, Hangfire dashboard behind `system` claim, 4 new Grafana panels, +25 tests); Plan 008 Phases 3–4 (7 remaining leaves + `AppSidebar`/`AppTopBar`/`MobileAppShell`/`DesktopAppShell`/`BreakpointLayout`/`ChatDock`/`ChatSurface`/`OneTapPrompts`, +29 tests) |
| **Sprint 6 · Views / Ship polish** | 🟡 in progress | Core views + API wiring landed (see **Sprint 6 — landed vs remaining**); exit gate (success criteria + full Phase 6 checklist) still open |

### Sprint 6 — landed vs remaining

**Landed (high level)**

- **Plan 008 Phase 5 (partial):** TodayView, ListView, ReviewView, ReachView fed from **correct `PagedResult` unwraps**; **`GET /todos` filters** include **`goalId`** (backend) + **`status=All`** where needed for completed rows; **`GoalView`** at `/goals/:goalId` with **decompose** + **`useGoalsStore`** + sidebar links; **ReviewView** lists **conversation summaries**, picks **WeeklyReview**, loads **detail**; **Chat** conversation create type aligned with API; **`CompleteProfileView`** unchanged.
- **Plan 008 Phase 6 (partial):** **`npm run test:e2e`** (`build` + Playwright): **axe-core** on public **`/dev/home`**; **dev diagnostics** overlay (DEV); **Toast** focus selector aligned with focus-ring invariant; **MSW** defaults return paged shapes.
- **Backend:** **`GetTodosQuery`** optional **`GoalId`** filter for goal-scoped todo lists.

**Still to close for Sprint 6 / Plan 008**

- **T36–T37, T39–T42, T43 (mocked API):** done in app + Playwright; full-stack re-check still part of T44.
- **T44** — full signed-in E2E against **docker-compose** (Playwright **`E2E_FULL_STACK=1`**); expand beyond current smoke.
- **T45** — Lighthouse CI gates.
- **T46** — re-enable **visual** job in CI (regenerate **Linux** reference PNGs; current committed snapshots are **win32** for local use).
- **T48** — final compliance sweep.
- **Exit gate:** five **[`features.md`](../features.md#success-criteria)** success criteria in staging + **`ci-synthetic-staging`** when infra exists.

### Current test count

| Stack | Tests | Status |
|---|---:|---|
| .NET `api` | 111 | ✅ |
| .NET infrastructure | 68 | ✅ |
| Python `agent` | 26 pass + 1 skip (contract placeholder) + 1 deselected (slow) | ✅ |
| Frontend Vue (Vitest) | 144 | ✅ |
| Frontend Playwright | a11y + shell (mocked API) in CI; visual baselines **skipped in CI**; full-stack optional via `E2E_FULL_STACK` | ✅ / ⏭ |
| **Total unit/integration green** | **349** | 0 red |

### What's blocking Sprint 6

Nothing structural — remaining work is **QA / Phase 6 completion**: expand Playwright coverage, Lighthouse + visual baselines, success-criteria dry run, and any ADR-table routes (e.g. `/settings/*`, `/inbox`) not yet in the router. **OAuth / OpenRouter / Twilio live smoke** still need real credentials (see below).

### What's still blocked by external credentials

- Live Auth0 OIDC smoke tests (code + integration tests are green; real tenant round-trip needs Auth0 application secrets).
- Live OpenRouter chat turns (agent unit tests use `respx` with scripted token streams).
- Live SendGrid / Slack / Twilio delivery (code + WireMock tests are green; real delivery needs vendor accounts + verified sender domain / workspace / from-number).
- Staging k8s cluster for `ci-synthetic-staging.yml` + the docker-publish workflow.

---

## Plan Index

| Plan | Title | Tasks | Phases | ADR |
|------|-------|------:|------:|-----|
| [Plan 003](plan-003-architecture-overview.md) | Architecture Overview — repo, stack, containers (incl. Python agent), CI, observability | 50 | 6.5 | [ADR-003](../adr-003-architecture-overview.md) |
| [Plan 005](plan-005-data-model.md) | Data Model — EF Core, entities, migrations, tenant column | 32 | 5 | [ADR-005](../adr-005-data-model.md) |
| [Plan 004](plan-004-visual-design.md) | Visual Design System — tokens, typography, themed components | 40 | 5 | [ADR-004](../adr-004-visual-design.md) |
| [Plan 006](plan-006-authentication-and-multi-tenancy.md) | Authentication & Multi-tenancy — OAuth, cookies, query filter, `AgentService` scheme | 42 | 6 | [ADR-006](../adr-006-authentication-and-multi-tenancy.md) |
| [Plan 007](plan-007-backend-api.md) | Backend API — endpoints, MediatR, ProblemDetails, OpenAPI, `/internal/*` | 40 | 6.5 | [ADR-007](../adr-007-backend-api.md) |
| [Plan 001](plan-001-conversational-agent.md) | Conversational Agent — Python sidecar, vendored harness, OpenRouter, chat SSE | 41 | 6 | [ADR-001](../adr-001-conversational-agent.md) |
| [Plan 002](plan-002-notifications-and-scheduling.md) | Notifications & Scheduling — Hangfire, channel providers, prefs | 36 | 5 | [ADR-002](../adr-002-notifications-and-scheduling.md) |
| [Plan 008](plan-008-frontend-components.md) | Frontend Components — Vue views, stores, API client, PWA, voice | 48 | 6 | [ADR-008](../adr-008-frontend-components.md) |
| [Plan 009](plan-009-testing-and-quality.md) | Testing & Quality — shared factories, contract-test pattern, mutation testing, CI + flake policy | 27 | 6 | [ADR-009](../adr-009-testing-and-quality.md) |
| **Total** | | **356** | **47** | |

---

## Dependency Graph

```
                                  ┌──────────────┐
                                  │ Plan 003     │  foundation — must land first
                                  │ Architecture │  (incl. Python agent scaffold
                                  └──────┬───────┘   + Traefik path split)
                                         │
                    ┌────────────────────┼────────────────────────┐
                    ▼                    ▼                        ▼
             ┌──────────┐         ┌──────────┐             ┌──────────┐
             │ Plan 005 │         │ Plan 004 │             │ (Plan 003
             │ Data     │         │ Visual   │             │  continues:
             │ Model    │         │ Design   │             │  k8s, CI,
             └─────┬────┘         └────┬─────┘             │  observability)
                   │                   │                   └──────────┘
                   ▼                   │
             ┌──────────┐              │
             │ Plan 006 │              │
             │ Auth +   │              │
             │ Agent    │              │
             │ scheme   │              │
             └─────┬────┘              │
                   │                   │
                   ▼                   │
             ┌──────────┐              │
             │ Plan 007 │              │
             │ Backend  │              │
             │ API +    │              │
             │ /internal│              │
             └─────┬────┘              │
                   │                   │
          ┌────────┴─────────┐         │
          ▼                  ▼         │
   ┌─────────────┐    ┌───────────┐    │
   │ Plan 001    │    │ Plan 002  │    │
   │ Agent       │    │ Notifs    │    │
   │ (Python)    │    │ (.NET)    │    │
   └──────┬──────┘    └─────┬─────┘    │
          │                 │          │
          └────────┬────────┴──────────┘
                   ▼
             ┌──────────┐
             │ Plan 008 │   consumes tokens (004), API client (007),
             │ Frontend │   auth cookie (006), SSE envelope (001/007),
             │          │   prefs payload (002)
             └──────────┘
```

Exact `Depends on` and `Feeds into` are declared in each plan's header — treat those as authoritative.

**Cross-track note:** Plan 001 is the **Python track**; Plans 005/006/007/002 are the **.NET backend track**; Plans 004/008 are the **frontend track**. Plan 003 sets up scaffolding for all three.

---

## Suggested Sprint Schedule

Two-week sprints, assuming one .NET backend, one Python-agent, and one frontend track can run in parallel after Sprint 0. Task counts per sprint are upper bounds; reorder phases within a plan as capacity shifts. **No sprint starts until its predecessor's deliverables have landed on `main`.**

### Sprint 0 · Foundation (1 sprint)

The cold-start sprint. Nothing else can begin without it.

| Track | Scope | Tasks |
|-------|-------|------:|
| Whole team | [Plan 003 — Phases 1–3.5](plan-003-architecture-overview.md) (repo, .NET solution, Vite scaffold, Python `src/agent/` scaffold) | ~24 |
| Whole team | [Plan 009 — Phase 1](plan-009-testing-and-quality.md) (`tests/README.md`, `tests/invariants.md`, flake-triage runbook) | 3 |

**Exit gate:** `dotnet run` boots an empty API on :5000, `npm run dev` boots the Vue app on :5173, `uvicorn app.main:app` (from `src/agent/`) boots the empty agent on :8080 with `/health` returning 200, CI runs on PRs across all three stacks, tokens.css + app.css from `src/frontend/` are importable by the Vue project, and the testing rules are documented in `tests/README.md`.

### Sprint 1 · Persistence & Visual primitives & Platform polish (parallel tracks)

| Track | Scope | Tasks |
|-------|-------|------:|
| .NET backend | [Plan 005 — full](plan-005-data-model.md) | 32 |
| Frontend | [Plan 004 — Phases 1–2](plan-004-visual-design.md) (tokens port, theming mechanics, a11y guardrails) | ~10 |
| Platform | [Plan 003 — Phases 4–6](plan-003-architecture-overview.md) (Docker, Traefik path split, Prometheus/Grafana/Loki scraping both api + agent, k8s for all three services, CI polish) | ~25 |
| Quality | [Plan 009 — Phases 2–4](plan-009-testing-and-quality.md) (.NET `Violet.Testing` library, Python factories/conftest, frontend factories + MSW presets + Playwright auth fixture) | ~13 |

**Exit gate:** migrations apply on boot; every user-scoped entity has `OwnerId` + index; Traefik compose + k8s correctly route `/api/v1/conversations/*/messages` to the `agent` container and everything else to `api`; Prometheus scrapes both `/metrics` endpoints; factories exist on all three stacks and are reachable from a new test on any PR.

### Sprint 2 · Identity & Visual composites (parallel tracks)

| Track | Scope | Tasks |
|-------|-------|------:|
| .NET backend | [Plan 006 — full](plan-006-authentication-and-multi-tenancy.md) (OAuth, cookie, `ICurrentUser`, query filter, **`AgentService` scheme, `AGENT_SERVICE_TOKEN` rotation, `/api/v1/auth/whoami`**) | 42 |
| Frontend | [Plan 004 — Phases 3–4](plan-004-visual-design.md) (primitives + composite components) | ~20 |
| Quality | [Plan 009 — Phases 5–6](plan-009-testing-and-quality.md) (mutation + E2E + synthetic CI, analyzers, invariants enforcement) | ~11 |

**Exit gate:** integration test proves user A cannot read user B's data; login flow works end-to-end for Auth0 (Google connection); `/api/v1/auth/whoami` returns the claims shape the sidecar consumes; `/internal/*` rejects Cookie auth and `/api/v1/*` rejects the `AgentService` scheme; composite Vue components render pixel-parity against `src/frontend/`.

### Sprint 3 · HTTP contract (including `/internal/*`) & Visual shell (parallel tracks)

| Track | Scope | Tasks |
|-------|-------|------:|
| .NET backend | [Plan 007 — full](plan-007-backend-api.md) (endpoints, ProblemDetails, OpenAPI, SSE wire-contract spec + contract-test fixture, **`MapInternalEndpoints` for `/internal/messages`, `/internal/conversations/{id}/context`, `/internal/score-nudges`, `/internal/weekly-review`**) | 40 |
| Frontend | [Plan 004 — Phase 5](plan-004-visual-design.md) (shells, navigation, showcase, parity sign-off) | ~10 |

**Exit gate:** `swagger.json` is generated and stable; every public endpoint is under `RequireUser` or `RequireOwner`; all four `/internal/*` endpoints enforce `OwnerId == X-Acting-User-Id` and reject cross-user requests with 403; the `SseChatContractTests` fixture is publishable and runs green against the reference stub.

### Sprint 4 · Python agent + Notifications backend + Frontend plumbing (three tracks)

| Track | Scope | Tasks |
|-------|-------|------:|
| Python agent | [Plan 001 — full](plan-001-conversational-agent.md) (vendored harness, OpenRouter provider, cookie passthrough + `/api/v1/auth/whoami`, internal callback client, SSE endpoint, turn loop, tool catalogue, safety/observability/tests) | 41 |
| .NET backend | [Plan 002 — Phases 1–3](plan-002-notifications-and-scheduling.md) (foundations, providers, dispatcher/scheduler) | ~25 |
| Frontend | [Plan 008 — Phases 1–2](plan-008-frontend-components.md) (Vite/PWA plumbing, API client, router, stores) | ~20 |

**Exit gate:** end-to-end chat works — user cookie → `POST /api/v1/conversations/{id}/messages` → agent sidecar streams tokens → tool calls invoke `/api/v1/todos` via the forwarded cookie → `event: done` fires → assistant `Message` row persists via `POST /internal/messages`; SendGrid/Slack/Twilio providers pass contract tests; Hangfire dashboard reachable in dev.

### Sprint 5 · Notifications surface & Frontend composition

| Track | Scope | Tasks |
|-------|-------|------:|
| .NET backend | [Plan 002 — Phases 4–5](plan-002-notifications-and-scheduling.md) (endpoints, webhooks, observability) | ~11 |
| Frontend | [Plan 008 — Phases 3–4](plan-008-frontend-components.md) (presentational leaves, shell + sidebar + chat dock) | ~20 |

**Exit gate:** user can edit notification preferences through the API; chat dock streams against the live Python sidecar; Hangfire calls `/internal/score-nudges` and `/internal/weekly-review` on the sidecar and commits results back. (Voice/mic capture is **not** in the current client.)

### Sprint 6 · Views & Ship polish

| Track | Scope | Tasks |
|-------|-------|------:|
| Frontend | [Plan 008 — Phases 5–6](plan-008-frontend-components.md) (container views, polish, a11y, PWA, E2E) | ~28 |
| Whole team | End-to-end success-criteria pass (see below) | — |

**Exit gate:** all five [`features.md`](../features.md#success-criteria) success criteria pass in staging:

1. New user → sign in with Google (Auth0) → type-capture a task in chat → receive a Slack reminder, under 60s wall clock.
2. ≥ 95% capture accuracy against the golden set.
3. Agent first-token ≤ **1.2s** (budget adjusted for the OpenRouter hop, see ADR-001) and total ≤ 5s on ≥ 95% of messages.
4. Lighthouse installable/a11y/perf ≥ 90 on mobile.
5. Zero cross-user data leaks across the test suite — including the Python sidecar path.

---

## Cumulative Task Count by Sprint

| Sprint | New tasks completed | Cumulative |
|--------|--------------------:|-----------:|
| 0 | ~27 | 27 |
| 1 | ~80 | 107 |
| 2 | ~73 | 180 |
| 3 | ~50 | 230 |
| 4 | ~86 | 316 |
| 5 | ~31 | 347 |
| 6 | ~28 (partial — see Sprint 6 detail) | **375** ≈ 355 plan tasks + release-polish overspill |

Sprint 6 has **not** burned the full ~28 tasks yet; treat the cumulative row as the **release target**, not a claim that Sprint 6 is finished.

---

## How to use this document

1. **Pick up work** from the phase of the plan the current sprint is in. Plans are ordered top-to-bottom within a phase.
2. **Check the box** in the plan doc when a task ships (merged to `main` with CI green).
3. **Re-plan, don't reshape.** If scope grows mid-sprint, move tasks to a later sprint in this doc rather than inflating the ADR. If the ADR itself is wrong, update the ADR first, then the plan.
4. **Amend this backlog** at sprint boundaries only — otherwise the task-level plan docs are the fast-moving surface and this stays stable.
5. **Each Done-when gate** at the top of a plan is the acceptance bar for cutting over to the next sprint that consumes it.

---

## Not in this backlog

- Items from [`features.md`](../features.md) marked `[Later]` — sharing, recurring tasks, subtasks, attachments, offline editing, audit history, import/export, push notifications, email/password sign-up.
- Direction 02 (morning brief) and Direction 03 (the page) surfaces from [ADR-004](../adr-004-visual-design.md) — reserved in tokens, not built.
- Server-side voice transcription (a Python Whisper worker would live naturally in the `agent` sidecar — deferred to post-v1).
- Multi-tenant SaaS, team accounts, RAG over long history, dedicated iOS/Android apps — all tagged Future in [`features.md`](../features.md).

If any of these turns up in a sprint planning conversation, update [`docs/pitch.md`](../../docs/pitch.md) and [`features.md`](../features.md) **first**, then draft an ADR amendment, then add a plan — only then does it land here.
