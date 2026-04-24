# Design

Design package for the conversational task manager described in [`docs/pitch.md`](../docs/pitch.md).

This folder is the canonical source of design intent. The pitch tells us *what* we're building; the artifacts here tell us *how*.

## Reading Order

1. [`features.md`](features.md) — what the product does (the *what*)
2. [`adr-001-conversational-agent.md`](adr-001-conversational-agent.md) and [`adr-002-notifications-and-scheduling.md`](adr-002-notifications-and-scheduling.md) — the headline surfaces (chat + outbound reach)
3. [`adr-003-architecture-overview.md`](adr-003-architecture-overview.md) — stack, layering, scope, glossary
4. [`adr-004-visual-design.md`](adr-004-visual-design.md) — the "Violet" design system (tokens, typography, components)
5. ADR-005 → ADR-008 — supporting topic decisions, in numeric order
6. [`adr-009-testing-and-quality.md`](adr-009-testing-and-quality.md) — cross-cutting testing rules every other ADR's tests honor

Each ADR's Context section names the feature area(s) from `features.md` it supports. Later ADRs build on earlier ones via relative links and never re-decide what an earlier ADR owns.

## Index

### Specifications

| Doc | Purpose | Status | Date |
|-----|---------|--------|------|
| [Feature Specification](features.md) | Vision, personas, MVP/Later feature list, success criteria | Active | 2026-04-18 |

### Architecture Decision Records

| ID | Title | Status | Date |
|----|-------|--------|------|
| [ADR-001](adr-001-conversational-agent.md) | Conversational Agent | Accepted | 2026-04-18 |
| [ADR-002](adr-002-notifications-and-scheduling.md) | Notifications & Scheduling | Accepted | 2026-04-18 |
| [ADR-003](adr-003-architecture-overview.md) | Architecture Overview | Accepted | 2026-04-18 |
| [ADR-004](adr-004-visual-design.md) | Visual Design System — "Violet" | Accepted | 2026-04-20 |
| [ADR-005](adr-005-data-model.md) | Data Model | Accepted | 2026-04-18 |
| [ADR-006](adr-006-authentication-and-multi-tenancy.md) | Authentication & Multi-tenancy | Accepted | 2026-04-18 |
| [ADR-007](adr-007-backend-api.md) | Backend API | Accepted | 2026-04-18 |
| [ADR-008](adr-008-frontend-components.md) | Frontend Components | Accepted | 2026-04-18 |
| [ADR-009](adr-009-testing-and-quality.md) | Testing & Quality | Accepted | 2026-04-20 |

## ADR Format

Every ADR follows this section order:

- **Status** — Proposed / Accepted / Deprecated / Superseded
- **Date** — When the decision was made
- **Context** — What forces drove the decision; cites `features.md` for the feature(s) supported
- **Decision** — What we're doing
- **Rationale** — Why this approach over the alternatives
- **Consequences** — Positive and negative outcomes
- **Alternatives Considered** — What we evaluated and rejected
- **Compliance & Review** — How we'll know if a future PR violates the decision

## Cross-Cutting Ownership

To prevent the same decision being argued in two ADRs, each cross-cutting concern has a single owner. See the *Compliance & Review* section of each ADR for the exact list. High-level summary:

- **Visual design** (tokens, typography, palette, component visual spec, accent/bubble themes) → ADR-004
- **Persistence shape** (entities, identifiers, audit fields, indexes) → ADR-005
- **Identity & authorization** (OAuth, per-user isolation) → ADR-006
- **HTTP contract** (URL model, status codes, errors, validation, versioning) → ADR-007
- **UI shape** (components, stores, router, API client) → ADR-008
- **LLM integration** (provider, prompt, tools, streaming, voice) → ADR-001
- **Outbound delivery & scheduling** (email/Slack/SMS, background jobs) → ADR-002
- **Testing tiers, factories, flake/speed rules, contract-test pattern** → ADR-009
- **Stack, scope, glossary** → ADR-003
- **Feature scope, MVP boundary** → `features.md`

## Adding a New ADR

1. Confirm the change is consistent with [`docs/pitch.md`](../docs/pitch.md) and [`features.md`](features.md). If it isn't, update those first.
2. Number sequentially: `adr-NNN-<slug>.md`.
3. Use the format above.
4. Add an entry to the index table in this README.
5. If the new ADR supersedes an existing one, mark the old one **Superseded by ADR-NNN** and link both ways.

## Relationship to `docs/adr/`

The folder at [`../docs/adr/`](../docs/adr/) holds an earlier ADR set derived from a generic technical brief. It is **superseded** by this `Design/` package — it is preserved only for reference. New decisions live here.
