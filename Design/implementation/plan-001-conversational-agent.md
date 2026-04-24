# Implementation Plan — ADR-001: Conversational Agent

**ADR:** [adr-001-conversational-agent.md](../adr-001-conversational-agent.md)
**Depends on plans for:** 003 (stack skeleton incl. the new Python `agent` service scaffold, Dockerfile, Traefik path routing, k8s Deployment), 005 (`Conversation`/`Message` aggregates), 006 (the `GET /api/v1/auth/whoami` endpoint and the `AgentService` auth scheme for `/internal/*`), 007 (the `/internal/*` endpoints — `POST /internal/messages`, `GET /internal/conversations/{id}/context`, `POST /internal/score-nudges`, `POST /internal/weekly-review`)
**Feeds into plans for:** 002 (the `set_reminder` tool and the weekly-review / proactive-nudge Hangfire jobs call back into this sidecar), 008 (chat dock, voice button, and `ToolCallIndicator` bind to the SSE events this plan emits)

## Scope recap

Stand up the Python `agent` sidecar that hosts the chat SSE endpoint, runs the per-turn LLM loop against OpenRouter (default chat model `moonshotai/kimi-k2.5` / Moonshot Kimi 2.5), and executes every tool as an HTTP call back to the .NET `api` using the caller's forwarded cookie. The sidecar has no database access. A vendored third-party Python agentic harness (Apache-2.0 licensed, pinned by commit SHA, documented in `src/agent/HARNESS.md`) provides the turn loop and tool-use orchestration; FastAPI + Uvicorn provides the HTTP edge. Persistence and prompt context load via two sidecar-only `/internal/*` endpoints on the .NET API using a service bearer + `X-Acting-User-Id`.

## Deliverables

- `src/agent/` directory with `pyproject.toml`, `uv.lock`, `Dockerfile`, and `HARNESS.md`
- `src/agent/vendor/harness/` — vendored upstream at a pinned commit
- `src/agent/app/main.py` — FastAPI app with `/health`, `/health/ready`, `/metrics`, and `POST /api/v1/conversations/{id}/messages`
- `src/agent/app/turn.py` — glue between the harness turn loop and the SSE emitter
- `src/agent/app/prompts.py` — system prompt assembly (identity, tools, discipline, safety sections; caching-friendly)
- `src/agent/app/provider.py` — OpenRouter configuration (OpenAI-compatible), model selection per use case
- `src/agent/app/auth.py` — cookie forwarding and `/api/v1/auth/whoami` resolution
- `src/agent/app/internal_client.py` — service-token-authenticated client for `/internal/*` with `X-Acting-User-Id`
- `src/agent/app/tools/` — one HTTP-adapter module per tool in the ADR catalogue
- `src/agent/app/metrics.py` — Prometheus metric registration
- Traefik route mapping `/api/v1/conversations/*/messages` to `agent`, everything else to `api` (landed via plan-003)
- k8s `Deployment`, `Service`, and `ConfigMap` for the `agent` pod (landed via plan-003)
- Integration + isolation tests under `src/agent/tests/`

## Tasks

### Phase 1 — Sidecar scaffold

- [ ] **T1** — Create `src/agent/` directory with `pyproject.toml` pinning Python 3.12; adopt `uv` for lockfile + install; generate initial `uv.lock`
- [ ] **T2** — Add FastAPI + Uvicorn; scaffold `src/agent/app/main.py` with `/health` (liveness) and `/health/ready` (readiness — returns 503 until config loaded)
- [ ] **T3** — Write `src/agent/HARNESS.md` documenting the upstream project, license (Apache-2.0), pinned commit SHA, rationale for this harness over alternatives, and the update procedure (bump SHA → PR → run integration tests → ship)
- [ ] **T4** — Vendor the harness under `src/agent/vendor/harness/` (git subtree or checked-in tarball bound to the SHA in `HARNESS.md`); add a CI check that fails on drift between `HARNESS.md` and the vendored tree
- [ ] **T5** — Multi-stage Dockerfile: build stage runs `uv sync --frozen`; runtime stage is slim, non-root, exposes :8080 for HTTP and :9000 for metrics
- [ ] **T6** — Typed config module (`src/agent/app/config.py`) reading `OPENROUTER_API_KEY`, `AGENT_SERVICE_TOKEN`, `API_BASE_URL`, `AGENT_CHAT_MODEL` (default `moonshotai/kimi-k2.5`), `AGENT_PLAN_MODEL` (`anthropic/claude-opus-4.7`), `AGENT_SCORE_MODEL` (`anthropic/claude-haiku-4.5`); fail fast if required secrets missing

### Phase 2 — Harness & provider wiring

- [ ] **T7** — Import and initialize the vendored harness inside the FastAPI app startup; expose its turn-loop API via a small facade so the rest of the code is harness-agnostic
- [ ] **T8** — Configure the harness's OpenAI-compatible provider against OpenRouter: `base_url=https://openrouter.ai/api/v1`, API key from config, required `HTTP-Referer` and `X-Title: Violet` headers injected on every request
- [ ] **T9** — Per-use-case model resolver: `resolve_model(use: Literal["chat","plan","score"]) -> str` pulling from the three `AGENT__*_MODEL` env vars
- [ ] **T10** — System prompt assembly module (`src/agent/app/prompts.py`): four sections (identity, tool catalogue from schemas, output discipline, safety); emit in a structure the harness flags for provider-level prompt caching

### Phase 3 — Auth passthrough & callback clients

- [ ] **T11** — Shared `httpx.AsyncClient` for the .NET api (`src/agent/app/api_client.py`), base URL from config, with sensible timeouts (connect 2s, read 30s) and one retry on 5xx
- [ ] **T12** — Cookie-forwarding helper: read the session cookie off the incoming FastAPI request, attach to outbound `httpx` calls; refuse to proceed if absent
- [ ] **T13** — User resolver: call `GET /api/v1/auth/whoami` with the forwarded cookie on SSE connection open; cache the `User.Id`, display name, and time zone for the life of the request
- [ ] **T14** — Internal callback client (`src/agent/app/internal_client.py`): injects `Authorization: Bearer ${AGENT_SERVICE_TOKEN}` and required `X-Acting-User-Id: <guid>`; hard-refuses any path that does not start with `/internal/`
- [ ] **T15** — FastAPI `Depends`-based providers that return per-request instances of the cookie client (for tool calls) and the internal client (for persistence/context)

### Phase 4 — SSE endpoint, turn loop, persistence

- [ ] **T16** — `POST /api/v1/conversations/{id}/messages` FastAPI route; validate the body shape; open a `StreamingResponse` with `Content-Type: text/event-stream`
- [ ] **T17** — SSE emitter helper that serializes a `(event, payload)` pair in the `event: …\ndata: <json>\n\n` wire format and yields bytes for the `StreamingResponse` generator
- [ ] **T18** — Persist the user message via `POST /internal/messages` **before** calling the LLM (so conversation history is complete even if the model call fails)
- [ ] **T19** — Load prompt context via `GET /internal/conversations/{id}/context`; cap at the last 20 messages + today-summary payload
- [ ] **T20** — Drive the harness turn loop; on each token chunk emit `event: token` with `{ "delta": "..." }`
- [ ] **T21** — On tool invocation from the harness: emit `event: tool_call` with `{ id, name, arguments }`, dispatch through the tool registry (Phase 5), then emit `event: tool_result` with `{ id, ok, summary }` and feed the result back to the harness
- [ ] **T22** — Background task emits `event: heartbeat` every 15 seconds while a turn is in flight to defeat proxy buffering
- [ ] **T23** — On completion: persist the assistant message via `POST /internal/messages` with `Status=Completed`, then emit `event: done` with `{ "messageId": "<guid>" }` and close the stream
- [ ] **T24** — On client disconnect (FastAPI `request.is_disconnected()` or the cancellation token): cancel the outstanding OpenRouter request, persist a partial assistant message with `Status=Truncated`, log once, exit the generator
- [ ] **T25** — Error path: catch exceptions, emit `event: error` with `{ code, title }` matching the ADR-007 ProblemDetails shape, close cleanly; never leak a stack trace over the wire

### Phase 5 — Tool catalogue (each an HTTP adapter against `/api/v1/*`)

- [ ] **T26** — Tool registry + JSON-schema-based registration decorator in `src/agent/app/tools/__init__.py`; schemas are the source of truth for the catalogue line in the system prompt
- [ ] **T27** — Implement read tools `list_todos` (→ `GET /api/v1/todos`) and `get_today_summary` (→ `GET /api/v1/today`), mapping filter args to query strings
- [ ] **T28** — Implement todo-mutation tools `create_todo`, `update_todo`, `complete_todo`, `defer_todo`, `delete_todo` — all thin HTTP adapters forwarding the user's cookie
- [ ] **T29** — Implement list tools `list_lists`, `create_list`
- [ ] **T30** — Implement goal tools `list_goals`, `create_goal`, `decompose_goal`
- [ ] **T31** — Implement `set_reminder` against `POST /api/v1/scheduled-jobs` (ADR-002 preference-aware)
- [ ] **T32** — Implement `get_notification_preferences` against `GET /api/v1/notification-preferences`
- [ ] **T33** — Per-turn tool-call counter; on the 31st call emit a `tool_limit_exceeded` error event and close the turn

### Phase 6 — Safety, observability, tests

- [ ] **T34** — Prompt-injection defense: every user-supplied string (message body, task titles surfaced in context) is wrapped in `<user_message>…</user_message>` or a similarly labelled tag in the prompt
- [ ] **T35** — Per-user turn rate limit (60/hour) via in-process counter keyed on `X-Acting-User-Id`; exceeded → 429 response + `event: error { code: "rate_limited" }`
- [ ] **T36** — Prometheus metrics on `/metrics`: `llm_first_token_seconds`, `llm_total_seconds`, `llm_input_tokens_total`, `llm_output_tokens_total`, `llm_cost_usd_total`, `tool_calls_total{name}`, `tool_errors_total{name,code}`; histogram buckets tuned to ADR targets
- [ ] **T37** — Structured JSON logging (Loki-compatible): request id, acting user id, model, token counts, tool names, OpenRouter request id; **never** logs prompt or completion text
- [ ] **T38** — `/internal/score-nudges` and `/internal/weekly-review` endpoints on the sidecar that Hangfire calls via HTTP (registered in `plan-002`); both use the Haiku/Opus models via the same harness
- [ ] **T39** — Unit + integration tests (`pytest`): cookie forwarding, service-token refusal on `/api/v1/*`, SSE event ordering against a mocked OpenRouter, tool-limit enforcement, disconnect-mid-stream truncation marker
- [ ] **T40** — Cross-user isolation test: run the sidecar against a real .NET `api`, drive a turn as User A that tries to read a tool result containing User B's todo — assert it cannot succeed (the cookie scope on the .NET side rejects it)
- [ ] **T41** — Single-pod concurrency smoke test: 10 parallel SSE streams for 60s; p95 first-token latency stays within the ADR's 1.2 s budget

## Done when

- [ ] All tasks above complete
- [ ] ADR-001's Compliance & Review rules hold on any PR touching the `src/agent/` tree:
  - Tool implementations are HTTP adapters against `/api/v1/*` — **no direct DB imports**, no SQLAlchemy, no EF Core references in Python
  - No tool uses `AGENT_SERVICE_TOKEN` to reach a non-`/internal/*` path (grep check in CI)
  - No log line contains raw prompt/completion text (grep check against sample log output)
  - Conversation retention default (90 days) and per-turn tool-call limit (30) are unchanged or amended via this ADR
- [ ] End-to-end SSE happy path: user cookie → `/api/v1/conversations/{id}/messages` → user message persisted → OpenRouter call streams tokens → tool call invokes `POST /api/v1/todos` with cookie → todo appears in `GET /api/v1/todos` → `event: done` fires → assistant message row exists with `Status=Completed`
- [ ] Disconnect path persists `Status=Truncated` with partial assistant body
- [ ] Prometheus metrics visible via `/metrics`; dashboards defined (plan-003) render first-token and total-response panels with live data
- [ ] Contract tests prove the SSE event vocabulary matches ADR-007 verbatim (event names, payload shapes)
