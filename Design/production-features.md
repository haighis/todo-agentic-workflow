# Production features — scope evolution and MVP bar

This document records how the product grew beyond the original brief and lists the capabilities that should be treated as **required for a Production MVP** of the agentic workbench—not a minimal demo.

---

## Original ask

The starting request was intentionally small:

- **A small to-do task management API** — persist tasks, expose CRUD/list operations, and keep the surface area manageable.
- **A frontend** — let people create, view, update, and complete tasks through a conventional UI.

That implies a **traditional todo application**: human-authored tasks, straightforward state transitions, no ambient automation beyond what the user clicks.

---

## What we built instead: agentic workflow vision

Execution moved from “check items off a list” to **goal-directed work** where tasks are often **spawned, refined, and driven by an agent** inside a controlled workspace. The human stays in the loop for planning, approvals, and irreversible actions.

In practice, that introduced a different architecture and product shape:

| Theme | Beyond the original todo brief |
|--------|--------------------------------|
| **Agent runtime** | A harness-style loop (tool calls, permissions, streaming, session state) rather than only REST mutations on task rows. |
| **Inference gateway** | A messages / LLM API path (auth, routing, streaming, metering) instead of the API being purely “task records.” |
| **Goals and chat threads** | Goals and conversations (owner- or workspace-scoped), message history, and agent turns—treating work as a living session, not only a DB row. |
| **Conversational surfaces** | Chat-oriented UIs (empty state → transcript, tools visible in-thread, modes such as plan / auto / ask) aligned with agentic workflows. |
| **Workbench affordances** | Workspace context, linked repos/ports/files/tools panes—supporting “do work in an environment,” not only “toggle done.” |

So: the **original brief is still the conceptual floor** (tasks + API + UI), but the **delivery target is an agentic workbench** built on top of that direction.

---

## Features that sit *outside* the original todo-only scope

These are additive relative to “small todo API + frontend.” They exist to support the agentic vision:

1. **Streaming assistant turns** — token streaming and cancellation instead of single-shot HTTP responses for every interaction.
2. **Tool execution** — agent-invoked actions (read/write repo, shell, search, etc.) with visible tool cards / timelines in the UI.
3. **Human-in-the-loop gates** — explicit approve/deny (or equivalent) before sensitive or irreversible tool use.
4. **Goals and conversations** — create/list/update goals; persisted conversations and messages for chat surfaces; optional background jobs where the product uses them—not only a flat task list.
5. **Workspace tenancy** — authenticated access with workspace-scoped data (goals, conversations, lists, and tasks belong to a workspace).
6. **Multi-surface clients** — e.g. web session/chat experiences and optional mobile/workbench clients talking to the same backend contracts.
7. **Developer-oriented panels** — files, tools/deployment hints, exposed ports/links where the environment supports them (so the agent’s output is actionable).
8. **Agent operating modes** — e.g. plan vs autonomous vs ask-only behavior, model selection—tuning how aggressively the agent acts.
9. **Operational coupling** — dependency on inference providers, budgets/rate limits, and background provisioning jobs (where applicable).

*(Exact naming and endpoints vary by service; this list is intentionally product-level.)*

---

## Production MVP — required capabilities

The following are treated as **must-haves** to ship a credible production MVP—not an exhaustive roadmap, but the bar below which we should not call the agentic workbench “production-ready.”

### Identity, tenancy, and security

- Authenticated users with workspace-scoped goals, conversations, and task data (no cross-tenant bleed).
- Secrets and configuration managed for production (API keys, provider credentials, URLs)—no ad-hoc dev defaults in deployed environments.
- Transport security (HTTPS/TLS) for client ↔ API paths that carry tokens and conversation content.

### Core workflow: goals, conversations, and tasks

- Create and list goals and conversations within a workspace; clear lifecycle states for any provisioned environments (e.g. provisioning → ready / failed) and user-visible errors when provisioning fails.
- Persisted message history per conversation (or an explicit product decision that persistence is out of MVP—if it stays, it must be reliable).
- Baseline task semantics preserved where still relevant: users can still see and manage tasks that are not entirely subsumed by chat (even if the primary UX is agent-led).

### Agent and inference path

- Stable streaming for assistant output; stop/cancel that actually aborts work in progress where the stack supports it.
- Tool execution path that is reliable enough for daily use: timeouts, structured errors, and UI surfacing of failures.
- Permission prompts for actions that need explicit user approval before execution.
- Provider resilience: graceful degradation when the model or gateway is unavailable; rate limits and budgets so production is not a cost or abuse free-for-all.

### Product safety and trust

- Audit-friendly logging (who did what, on which workspace and conversation or goal) at a level appropriate for production support—not only ad-hoc developer logging.
- Clear disclosure in-product that an agent may propose actions; approvals enforced for risky operations.

### Client experience

- Primary web surface usable end-to-end: sign-in → pick/create workspace context → open a conversation (or goal-led flow) → chat → see tools and outcomes without dead ends.
- Explicit error states: offline, unauthorized, expired token, or failed agent run surfaced in UI copy—not silent failure.

### Operations

- Health checks for critical services (API, inference gateway, provisioning workers if used).
- Deployability: versioned artifacts, repeatable config, and a documented minimum environment for production (even if short—it must exist).

---

## How to read this document

- **“Original ask”** = baseline todo product.
- **“Beyond scope”** = intentional expansion toward an **agentic workflow** (this is not scope creep by accident—it is the adopted product direction).
- **“Production MVP”** = non-negotiables for shipping that direction safely; everything else can follow in phases.

When prioritizing work, **do not treat the traditional todo checklist as sufficient** for launch if the shipped experience is the agentic workbench—the MVP bar in the second half of this document applies.
