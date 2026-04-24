# ADR-003: Architecture Overview

**Status:** Accepted
**Date:** 2026-04-20 

## Context

Anchors every other ADR. Restates the chosen stack, the layered shape of the system, what is in and out of scope, and the vocabulary later ADRs use without re-defining.

Source documents:
- [`docs/pitch.md`](../docs/pitch.md) — product vision (canonical)
- [`features.md`](features.md) — feature areas A–F (canonical)

This ADR exists so that ADRs 001–006 don't each re-state the same context paragraph.

## Decision

### Stack

| Concern | Choice |
|---------|--------|
| API runtime | ASP.NET Core 8 (Minimal APIs) |
| Application orchestration | MediatR (CQRS) |
| ORM / DB | EF Core 8 + SQLite (single-instance MVP); migration path to PostgreSQL |
| Frontend | Vue 3 + Vite + Pinia + TypeScript |
| Frontend packaging | PWA via `vite-plugin-pwa` (installable shell only — no offline mutations per `features.md`) |
| Agent runtime | **Python 3.12 sidecar** (separate container) hosting a vendored Apache-2.0 agentic harness as the turn loop, served via FastAPI + Uvicorn. **No direct DB access**; tools call back into the .NET API. See ADR-001. |
| LLM provider | **OpenRouter** (OpenAI-compatible endpoint `https://openrouter.ai/api/v1`); default interactive chat model `moonshotai/kimi-k2.5` (Moonshot Kimi 2.5) |
| Background jobs | Hangfire on the same SQL store as the app |
| Email | SendGrid |
| Slack | Slack Web API (per-user OAuth grant) |
| SMS | Twilio |
| Voice | Browser-native Web Speech API only in v1 (no server-side transcription — revisit after shipping; would live in the Python sidecar) |
| Auth | OAuth 2.0 / OIDC — **Auth0** only; Google as Auth0 social connection (no email/password per pitch) |
| Containers | Docker (multi-stage) |
| Orchestration | Kubernetes + Traefik |
| Observability | Prometheus + Grafana + Loki; OpenTelemetry SDK |
| CI | GitHub Actions |

The pitch wins on every conflict with the older brief at `.agents/skills/todo-app-documentation.md`.

### Layered shape

```
┌─────────────────────────────────────────────────────────────────────────────┐
│ Frontend (Vue 3 PWA)                                                        │
│   Components ──► Stores (Pinia) ──► Generated API Client                    │
│   Chat-first surface • Classic list/form fallback                           │
└───────────┬──────────────────────────────────────┬──────────────────────────┘
            │ HTTPS (CRUD, auth, prefs)            │ SSE on
            │ → /api/v1/*                          │ /api/v1/conversations/{id}/messages
            ▼                                      ▼
┌──────────────────────────┐  Traefik ingress  ┌────────────────────────────────┐
│ api · ASP.NET Core 8     │ ◄──────────────► │ agent · Python 3.12 + FastAPI  │
│   Endpoints ► MediatR    │                  │   Vendored harness turn loop   │
│   Auth (OAuth/cookie)    │                  │   Tool registry (HTTP adapters)│
│   Domain (Aggregates)    │                  │                                │
│   Hangfire jobs          │                  │   ▲  every tool call:          │
│                          │ ◄── cookie ──────│   │  forward user's cookie     │
│   /internal/* (agent)    │ ◄─ service token─│   │  to api/v1/*               │
└─────────┬────────────────┘                  └──────┬─────────────────────────┘
          │                                          │
          ▼                                          ▼
┌─────────────────────┐   ┌────────────────────────────────────────────────┐
│ Infrastructure      │   │ External Integrations                          │
│   EF Core / SQLite  │   │   OpenRouter (LLM proxy → Claude/OpenAI/etc.)  │
│   ICurrentUser      │   │   Auth0 OIDC (Google connection)               │
│                     │   │   SendGrid / Slack / Twilio (notify)           │
└─────────────────────┘   └────────────────────────────────────────────────┘
```

Frontend code knows nothing about EF Core. Domain code knows nothing about HTTP, OpenRouter, or Hangfire. The Python sidecar knows nothing about the DB — every mutation and query goes through the .NET API. Those concerns sit in Infrastructure adapters behind Application-layer interfaces.

### In scope (v1)

Every feature line tagged `[MVP]` in [`features.md`](features.md). Summary:

- Conversational chat (text input in the current web client), with classic list/form fallback (Area A; voice capture deferred per `features.md`)
- One-tap prompts, goal decomposition, visual cues (Area B)
- Proactive nudges, weekly review, prioritization hints (Area C)
- Email / Slack / SMS reminders with user preferences (Area D)
- Auth0 OIDC + per-user data isolation (Area E)
- PWA install, keyboard nav, screen-reader support (Area F)

### Out of scope (v1)

Verbatim from the pitch's exclusion list and reproduced in `features.md`. Not repeated here — the spec is the canonical place. ADRs that propose any of those without an updated pitch are out of scope.

### Glossary

Used by every later ADR without re-definition.

- **Aggregate** — a domain entity cluster with one root (e.g. `TodoList` is the root, its `TodoItem`s are part of the aggregate).
- **Command** — a request to change state, named in the imperative (`CreateTodo`, `CompleteTodo`). Returns no data beyond identifiers/acknowledgement.
- **Query** — a request to read state without side effects (`GetTodos`, `GetTodayPlan`).
- **Handler** — the single class that processes one Command or Query.
- **Tool call** — a function-calling invocation emitted by the LLM via OpenRouter. The Python `agent` sidecar executes the tool as an HTTP call to the .NET `api` using the current user's forwarded cookie (see ADR-001). Runs as the current authenticated user.
- **Agent sidecar** — the Python 3.12 container that hosts the vendored agentic harness and the chat SSE endpoint. Peer to the .NET `api`, behind the same Traefik ingress. See ADR-001.
- **Channel** — an outbound notification path: email, Slack DM, SMS.
- **Nudge** — a system-initiated message to the user prompting attention (stale task, deferred task, weekly review).
- **OwnerId** — the FK column on every user-scoped row pointing to the owning `User`. Enforced everywhere by an EF Core query filter.
- **Store** (frontend) — a Pinia store: a slice of reactive state plus actions. Not a service.
- **View** (frontend) — a top-level routed component (a page).
- **DTO** — a wire-shape record. Distinct from domain entities; mapped at the endpoint boundary.

## Rationale

- **One stack, one runtime per layer.** Every choice above is the simplest viable option that meets a feature requirement. Substitutions require a new ADR.
- **Layered, not hexagonal-with-ceremony.** The diagram is small enough to keep in your head; richer patterns can come later if a real need emerges.
- **Single source of truth for scope.** ADRs cite `features.md`; `features.md` cites the pitch. No third place argues the MVP boundary.
- **Glossary up front.** Avoids each ADR re-defining "command" or "store" or "tool call" three different ways.

## Consequences

### Positive
- Every later ADR starts at "decide this *one* topic" instead of "first establish the world."
- Stack swaps (e.g. SQLite → Postgres, SendGrid → SES) are localized to the Infrastructure layer and don't ripple into Domain or API contracts.
- New contributors get the architecture in one read of one diagram.

### Negative
- This ADR will need to be revised the first time we add a major component (e.g. a vector DB, a real-time channel, a second LLM provider). That's expected — it's the *anchor*, not the whole story.
- The stack table looks long because the pitch demands a lot (LLM, voice, three notification channels, OAuth, PWA, K8s). Each is justified by a concrete feature; none is gratuitous.

## Alternatives Considered

- **Full microservices from day one.** Rejected — the .NET `api` remains a single deployable unit with Hangfire, CRUD, and auth all in-process. The one exception is the **Python `agent` sidecar**, split for language/ecosystem reasons (the agent toolchain is Python-first — see ADR-001), not for scaling or team boundaries. Two services, not twenty.
- **Agent in-process (original direction).** Rejected on revision — required bolting an LLM agent loop onto .NET where the ecosystem is thinner. The language cost is one container and one FastAPI app; the benefit is access to a vendored Python agent harness, OpenRouter, and the broader Python agent toolchain without adapters.
- **Hexagonal / Onion / Clean Architecture purity.** Rejected as a target — the principles (Domain doesn't depend on Infrastructure) are kept; the file-count overhead is not. We have Domain, Application, Infrastructure, API folders — that's enough layering for v1.
- **Polyglot persistence (e.g. Postgres for entities, Redis for sessions, vector DB for agent memory).** Rejected. SQLite suffices for entities; cookie sessions live in-process; agent memory at v1 is conversation history in SQL. Adding stores adds operational surface for no v1 feature win.

## Compliance & Review

- Any PR that introduces a new top-level dependency (LLM provider, queue, store, identity provider) must amend this ADR or supersede it.
- Any PR that proposes building something on the *Out of scope* list must update `docs/pitch.md` and `features.md` first.
- The glossary terms here are reserved — later ADRs use them as written, never with a redefined meaning.
