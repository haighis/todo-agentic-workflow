# Trade-offs and assumptions

This document captures **deliberate trade-offs** and **implicit assumptions** across the Violet / todo-agentic-workflow design package. Canonical detail lives in [`features.md`](features.md), [`docs/pitch.md`](../docs/pitch.md), and ADR-001 through ADR-009; this file is a reader’s digest for planning and reviews.

---

## Product and scope assumptions

- **Chat is the product; classic UI is fallback.** Investment prioritizes conversational capture, streaming, and agent behavior over parity feature depth in list/forms.
- **Single-user privacy is absolute.** Multi-tenant “team” SaaS, sharing, and collaboration are explicitly out of v1; isolation is designed around one human per account.
- **OAuth-only identity.** Google via **Auth0** (Universal Login) is the sign-in path; email/password is excluded, which assumes users can use Google and accept account-recovery limitations if that identity is lost.
- **PWA shell, not native stores.** Installability targets home-screen / Lighthouse-style quality; native App Store / Play apps are deferred.
- **No offline mutations.** The PWA may cache assets and use network-first reads for GETs, but users are assumed online for writes; conflict resolution and sync queues are unnecessary for v1.
- **Explicit non-goals are stable.** Recurring tasks, subtasks, attachments, push notifications, import/export, audit history, etc. are excluded until the pitch changes — implementations should not “slip in” infrastructure for them.

---

## Architecture and platform

| Choice | Trade-off |
|--------|-----------|
| **.NET API + Python agent sidecar** | **Gain:** Best-of-breed ecosystems (EF/MediatR vs. Python agent tooling). **Cost:** Two runtimes, two deployables, contributors need both stacks or strict boundary discipline. |
| **Traefik path-based routing** | **Gain:** Single public URL space (`/api/v1/...`). **Cost:** Ingress must stay correct; misroutes break chat vs. CRUD silently from the client’s perspective. |
| **Minimal layered architecture** | **Gain:** Small mental model, fast onboarding. **Cost:** Not full hexagonal ceremony — larger products may later need clearer ports/adapters if boundaries blur. |
| **SQLite for MVP → PostgreSQL path** | **Gain:** Simple local and early deployment. **Cost:** Hangfire multi-instance and heavy concurrency need Postgres; migration is a planned step, not “free.” |
| **Kubernetes + observability stack** | **Gain:** Production-shaped ops. **Cost:** Operational surface (Traefik, Prometheus, Grafana, Loki, secrets) for a product still validating fit. |

---

## Agent, LLM, and sidecar

| Choice | Trade-off |
|--------|-----------|
| **Vendored Python harness vs. hand-rolled loop** | **Gain:** Faster time-to-quality streaming + tool orchestration. **Cost:** Pinning, occasional upstream churn, fork risk if the project stalls. |
| **OpenRouter vs. direct Anthropic** | **Gain:** One billing surface, model swaps via config, outage fallback by changing model id. **Cost:** Extra network hop (~30–80 ms typical), margin on tokens, dependency on OpenRouter availability. |
| **Multi-model policy (Kimi chat + Claude plan/score)** | **Gain:** Cost/latency tuned per task type. **Cost:** More config, prompts may need re-tuning when changing families (e.g. chat or plan/score). |
| **Tools as HTTP to `/api/v1/*` with user cookie** | **Gain:** Agent actions ≡ user actions; auth and validation stay centralized. **Cost:** Per-tool HTTP overhead (small vs. LLM latency); no “fast path” DB access from Python. |
| **`AGENT_SERVICE_TOKEN` + `X-Acting-User-Id` on `/internal/*` only** | **Gain:** Message persistence and context load without giving the agent a second identity on CRUD. **Cost:** Shared secret to rotate and protect; bug in handler placement could widen blast radius. |
| **SSE for chat** | **Gain:** Simple HTTP semantics, works with cookies. **Cost:** WebSockets sometimes better for bidirectional volume — not chosen for v1. |
| **Browser speech only in v1** | **Gain:** No transcription vendor or GPU path in MVP. **Cost:** Firefox / some embedded browsers hide voice; multilingual coverage depends on browser APIs. |
| **User content sent to LLM providers** | **Gain:** Product works as designed. **Cost:** Privacy policy and user expectations must cover third-party inference; no solicited special-category data assumed. |

---

## Data model and consistency

| Choice | Trade-off |
|--------|-----------|
| **UUIDv7 primary keys** | **Gain:** Non-sequential IDs across tenants; index-friendly ordering. **Cost:** Slightly larger keys vs. ints; migration stories for any external integrations must use opaque ids. |
| **Hard deletes, no soft delete / RowVersion** | **Gain:** Simpler queries, no ambient `IsDeleted` filters. **Cost:** Accidental deletion is irreversible in-app; concurrent edits from two devices can last-write-win without optimistic concurrency. |
| **`ScheduledJob` mirror + Hangfire** | **Gain:** User-visible queue aligned with jobs. **Cost:** Duplicate state — brief inconsistency windows if updates aren’t ordered carefully. |
| **90-day conversation retention** | **Gain:** Bounded storage and privacy posture. **Cost:** Long-tail “remember everything” not supported without product change. |

---

## Authentication and isolation

| Choice | Trade-off |
|--------|-----------|
| **Cookie session (HTTP-only) vs. JWT in SPA** | **Gain:** CSRF-friendly defaults with SameSite, no JS token parsing. **Cost:** Future native or third-party API clients likely need an additive Bearer scheme. |
| **EF global query filter + `OwnerId` enforcement + `RequireOwner`** | **Gain:** Defense in depth against cross-user leaks. **Cost:** Discipline required for `IgnoreQueryFilters` (whitelist only); misuse breaks the guarantee. |
| **Account linking by verified email** | **Gain:** Same human, multiple OAuth providers. **Cost:** Email-change edge cases need careful UX and consistency with provider data. |

---

## Notifications and scheduling

| Choice | Trade-off |
|--------|-----------|
| **Hangfire in-process + shared SQL store** | **Gain:** One fewer moving part than a separate queue service. **Cost:** SQLite limits multi-instance; dashboard auth must stay locked down; three vendor integrations (SendGrid, Slack, Twilio) to operate. |
| **Daily caps in UTC** | **Gain:** Simple implementation, avoids DST boundary bugs for caps. **Cost:** Caps are coarse vs. user-local “calendar day.” |
| **Quiet hours defer delivery** | **Gain:** Intent preserved; nothing silently dropped. **Cost:** More job rescheduling and state to reason about. |
| **Email / Slack / SMS only (no web push)** | **Gain:** Matches pitch. **Cost:** Users who live in push-only workflows may feel gaps until scope changes. |

---

## Frontend and UX

| Choice | Trade-off |
|--------|-----------|
| **Vue 3 + Vite + Pinia + TanStack Query** | **Gain:** Mainstream stack, good DX. **Cost:** Convention must be enforced (stores vs. services, query cache invalidation on SSE `done`). |
| **ChatDock always on** | **Gain:** Reinforces chat-primary positioning. **Cost:** Layout complexity on small screens; careful a11y for focus order. |
| **PWA without offline write queue** | **Gain:** Smaller SW and fewer edge-case bugs. **Cost:** Offline capture not supported — assumed acceptable per scope. |
| **Violet design system (tokens, Direction 01 only for v1)** | **Gain:** Cohesive editorial look; later directions kept token-compatible. **Cost:** Prototype HTML/CSS is reference, not drop-in production — engineering must still implement ADR-008 faithfully. |

---

## Testing and quality

| Choice | Trade-off |
|--------|-----------|
| **Invariant-first vs. line-coverage thresholds** | **Gain:** Tests prove ADR rules and security properties. **Cost:** Coverage percentages underreport “feel-good” metrics; reviewers must read invariant mapping. |
| **Mutation testing on selected layers** | **Gain:** Stronger signal on logic bugs. **Cost:** Nightly-style cost and tuning; noisy on thin UI wrappers. |
| **Zero flake retries in CI** | **Gain:** Forces real fixes. **Cost:** Occasional instability blocks merge until addressed — assumes team culture supports fast flake triage. |
| **Factories per test, no shared DB seeds** | **Gain:** Fewer order-dependent flakes. **Cost:** Slightly more boilerplate than global fixtures. |

---

## Cross-cutting risks to monitor

1. **OpenRouter or upstream model outage** — Chat degrades; classic UI should remain usable; break-glass model switching may reduce quality until prompts are retuned.
2. **`AGENT_SERVICE_TOKEN` compromise** — Rotate immediately; internal endpoints must never accept that token on `/api/v1/*`.
3. **SQLite + horizontal scale** — Attempting multiple API replicas before Postgres + Hangfire clustering invites job duplication or DB locking pain.
4. **Cost and latency SLOs** — LLM spend and P95 latencies are budgeted; product behavior that increases tokens or tool loops will move the cost curve quickly.

---

## When to revise this document

Update this file (or supersede sections) when:

- The pitch or `features.md` changes MVP boundaries.
- A major ADR is amended (new provider, new store, auth model change).
- Operational reality disproves an assumption (e.g., single-instance SQLite is no longer tenable).

---

*Last reviewed against Design ADRs 001–009 and `features.md` (2026-04-18–2026-04-20 decision dates).*
