# ADR-004: Visual Design System — "Violet"

**Status:** Accepted
**Date:** 2026-04-20

## Context

The pitch asks for an **editorial, magazine-like** feel — "capture what's in your head in plain language" rendered as a product you want to open, not one you have to operate. The Violet Design System was produced in [`claude.ai/design`](https://claude.ai/design) and lives as a runnable prototype at [`src/frontend/`](../src/frontend/). This ADR promotes it from "prototype in a folder" to a decision the rest of the frontend has to honor.

Source documents:
- [`docs/pitch.md`](../docs/pitch.md) — product vision (canonical). The voice and feel intent originate here.
- [`features.md`](features.md) — especially **Section F** (Surfaces & accessibility) and the persona portraits for Priya and Marcus.
- [`src/frontend/`](../src/frontend/) — the prototype bundle. Treat the HTML/CSS there as the **visual reference spec**, not as production code.

This ADR is the owner of anything that would cause a designer to say "that doesn't look like Violet." It does **not** own component architecture — Vue components, Pinia stores, and the router live in [ADR-008](adr-008-frontend-components.md). It does not own agent content/tone — that's [ADR-001](adr-001-conversational-agent.md). It does not own data or HTTP shape.

Supports feature areas: **A** (chat surface treatment), **B** (clarity cues), **C** (nudges, weekly review composition), **F** (surfaces, accessibility, installable PWA feel).

## Decision

### 1 · Design tokens — `src/frontend/styles/tokens.css`

All visual values are CSS custom properties in a single `:root`. No raw hex, `rgb()`, or pixel literals elsewhere — downstream components read from tokens. Full spec lives at [`src/frontend/styles/tokens.css`](../src/frontend/styles/tokens.css). Summary:

**Colors — oklch only.** Perceptually uniform, future-proof (wide-gamut displays), and the only way to keep four accent themes looking equally balanced.

- **Violets** (`--violet-50` → `--violet-900`) — dusty, desaturated, earthen. `--violet-600` is the signature brand color.
- **Earth neutrals** — `--bone` (page bg), `--sand`, `--linen`, `--stone`, `--clay-300` (secondary text), `--clay-500` (body text), `--ink`, `--ink-deep` (headlines). **No pure grey**; warm browns throughout.
- **Supporting accents** — `--clay` (terracotta), `--moss`, `--wheat`. Used sparingly.
- **Semantic** — `--success`, `--warning`, `--danger`, `--info`.
- **Hard prohibitions:** no neon, no pure grey, no rainbow gradients. Violations fail review.

**Typography — three faces, loaded from Google Fonts:**

| Role | Family | Use |
|------|--------|-----|
| Display | Fraunces (variable, opsz 9–144) | Headlines, agent prose, editorial callouts |
| Body | Inter Tight | UI chrome, forms, dense lists |
| Mono | JetBrains Mono | Timestamps, IDs, code |

Fraunces's `opsz` variation axis is used at display sizes (h1: `opsz 120`; h2: `72`; h3: `48`) so large type looks *drawn*, not just scaled. Scale is `--text-xs` (12px) through `--text-6xl` (84px).

**Spacing** — 13-step scale `--space-1` (2px) through `--space-13` (128px).
**Radii** — `--radius-sm/md/lg/xl/full` (4 / 8 / 14 / 24 / 999).
**Shadows** — `--shadow-paper-sm/md/lg` (warm-ink tinted) plus `--shadow-violet` for focus.
**Motion** — `--ease-out`, `--ease-soft`, and three durations: `--dur-hover` 120ms, `--dur-entrance` 200ms, `--dur-page` 400ms.

### 2 · Theming by data attribute

Four accent themes swap the single `--accent` variable via `body[data-accent="..."]`:

| Attribute | `--accent` |
|-----------|------------|
| `violet` (default) | `--violet-600` |
| `clay` | `oklch(55% 0.105 40)` |
| `moss` | `oklch(48% 0.065 140)` |
| `wheat` | `oklch(58% 0.090 80)` |

Three chat-bubble treatments swap via `body[data-bubble="..."]`:

- `editorial` (default) — no bubble; indented italic prose in Fraunces. The magazine look.
- `card` — soft paper card with left rule in accent.
- `minimal` — single-line ghost bubble; for dense chat sessions.

The user preference for accent and bubble is stored in `localStorage` under the prefix `violet_`. Changing either is non-destructive — text content is shared across all three.

### 3 · Surfaces — three product directions, one v1

The prototype explores three directions. **Only Direction 01 ships in v1.** The other two are reserved in the design system for future releases and kept visually consistent with v1 tokens so they can be added without rework.

- **Direction 01 · Editorial · chat-is-home `[MVP]`** — mobile (iOS-frame layout) + desktop (sidebar + center chat + right rail). Tab bar navigation: **Chat / Today / Review / Reach**. Chat is the primary surface; list and review are one tap away.
- **Direction 02 · Bolder · the morning brief `[Later]`** — full-bleed deep-violet opener ("Good morning, Noor — five things are waiting"). Reserved for a future "moment with the day" mode; do not build in v1.
- **Direction 03 · Novel · the page `[Later]`** — shared journal-style page; agent writes in the margin while the user writes in the body. Desktop-only. Reserved for future exploration.

The "later" directions are documented so we don't redecide them, and so tokens stay compatible if we ever build them.

### 4 · Canonical visual components

The prototype at [`src/frontend/components/`](../src/frontend/components/) defines the visual spec for:

- **Task row** — inline check, title, meta (project · due · overdue). See [`src/frontend/styles/app.css`](../src/frontend/styles/app.css) classes `.task-row`, `.task-inline`, `.task-inline-check`.
- **Chat bubble** — agent + user, three treatments as above.
- **Pills / chips** — default, `--accent`, `--danger`, `--moss`. Used for due dates, reminders, project tags.
- **Buttons** — `.btn--primary` (ink on bone), `.btn--ghost` (transparent with border), `.btn--accent` (themed accent).
- **Device frames** — `IOSDevice` (390×820) and `ChromeWindow` (used only for prototype staging; not shipped with the PWA).
- **Voice / speech UI** — removed from the prototype and production app; any future reintroduction is a new design pass, not a parity requirement.
- **Tab bar** — mobile primary nav, four equal items, active indicator.
- **Desktop layout** — `.desk` grid: 260px sidebar, 1fr main, 320px right rail.
- **Nudge card** — `.nudge-card` and `.nudge-card--tinted` variant. Content owned by [ADR-001](adr-001-conversational-agent.md); shape owned here.

### 5 · Accessibility

- **Focus ring** — universal, `--shadow-violet` box-shadow. Applied via `:focus-visible`, never suppressed.
- **Reduced motion** — `@media (prefers-reduced-motion: reduce)` forces animations/transitions to `0.01ms`. Respected globally.
- **Contrast** — every foreground-on-background pairing in the palette is validated against WCAG 2.1 AA before being added. `--fg-4` on `--bg` is the floor; anything lighter must not carry meaning.
- **Text-wrap** — `balance` on headings, `pretty` on body paragraphs.
- **Typography is never the only signal** — due/overdue/done states use color **and** a shape/stroke cue.
- **Typographic hierarchy maps to semantic HTML** — `<h1>`–`<h5>` carry the intended size; a `<div>` must not pretend to be a heading.

### 6 · Handoff to production

The prototype uses Babel-standalone + React 18 over CDN. Production ships as **Vue 3 + Vite** per [ADR-003](adr-003-architecture-overview.md). When porting:

- `src/frontend/styles/tokens.css` and `src/frontend/styles/app.css` transfer **as-is** — these are framework-neutral. Import them from the Vue app's entry point.
- Each JSX component maps 1:1 to a Vue SFC with identical class names and DOM shape. Visual output is the contract; internal structure is not.
- Google Fonts are fetched via `@import` in `tokens.css`. This is acceptable at MVP; if preloading becomes a Lighthouse blocker (see success criterion #4 in `features.md`), self-host and use `<link rel="preload">`.

## Rationale

**Why oklch over hex/rgb/hsl.** oklch is perceptually uniform — a 10% lightness change looks like a 10% change across the whole palette, so our four accent themes stay equally readable without hand-tuning each color. It also unlocks wide-gamut (P3) displays without a second palette. Browser support is now baseline across Chrome 111+, Safari 15.4+, Firefox 113+, covering the phones and laptops our personas use.

**Why Fraunces.** The pitch asks for "editorial, magazine-like." Fraunces is a free, variable serif with real old-style personality; its `opsz` axis makes large display text look properly drawn rather than a body-text face blown up. Paired with Inter Tight for UI chrome, we get the magazine/application tension Violet wants.

**Why three agent personalities, three bubble styles, four accents.** The chat transcript that produced Violet made this a user choice, not a designer choice. We honor that — the system ships with defaults (journaler / editorial / violet) but the tweak surface stays.

**Why ship only Direction 01.** Directions 02 and 03 are delightful but introduce surface patterns (full-bleed, margin-style writing) that would require additional navigation, copy, and voice work outside the MVP scope. Keeping them documented but out of build prevents scope creep while preserving the option.

**Why tokens in CSS rather than a JS design-tokens pipeline.** One source file, one format, zero build tooling needed for design iteration. Style Dictionary or similar can be added if/when we need to emit iOS / Android variants (not in v1 — see `features.md` Future).

## Consequences

**Positive.**
- One file (`tokens.css`) is the only thing a designer touches to re-skin the product — including theming across all four accents.
- Component visual spec is *runnable* (open `src/frontend/Violet Todo.html`) rather than just drawn — regressions are visible, not theoretical.
- Accent and bubble swap is a zero-refactor change — one `data-*` attribute.
- Accessibility affordances (focus, motion, contrast) baked into tokens, not bolted on per component.
- Directions 02 and 03 can be attempted later without re-deriving tokens.

**Negative.**
- Variable Fraunces + Inter Tight + JetBrains Mono total ~350 KB over the wire first-load. Mitigated by Google Fonts CDN + `display=swap`; if we breach the Lighthouse ≥ 90 bar we self-host and preload.
- oklch visual debugging tools are thinner than for hex/hsl; contributors need a sampler extension or the devtools color picker in oklch mode.
- Holding the "no hex in components" rule requires review vigilance — linters don't catch `color: #ffffff` out of the box. See Compliance below.
- The prototype is React/JSX but production is Vue. Ports must verify pixel parity against `src/frontend/` rather than relying on component structure.

## Alternatives Considered

- **Tailwind CSS + shadcn/ui (Vue port).** Excellent velocity, dense utility classes. Rejected because Tailwind's default palette pushes toward neutral greys + saturated brand colors, which is the *opposite* of the "dusty violet + warm earth" brief. Fighting Tailwind's defaults on every component is more friction than owning a token file.
- **Material Design 3.** Enterprise-grade accessibility and patterns, but the visual language is iconically Google — editorial is not in its vocabulary. Would require so much override it stops being Material.
- **System fonts only (`-apple-system`, `ui-sans-serif`).** Zero font payload; loses the editorial feel the pitch is explicit about. Revisit if Lighthouse becomes load-blocking.
- **HSL or RGB tokens.** Works today but doesn't carry into wide-gamut, and perceptual non-uniformity would make our accent-theme work harder.
- **Figma-as-source with a Figma tokens sync tool.** Deferred — our team is 1–2 people; a code-first token file is lower overhead until the team or the design surface grows.

## Compliance & Review

### What this ADR owns

- All token values (colors, typography scale, spacing, radii, shadows, motion).
- The four accent themes (violet / clay / moss / wheat) and the `data-accent` mechanism.
- The three chat-bubble treatments (editorial / card / minimal) and the `data-bubble` mechanism.
- The visual spec for every component in [`src/frontend/components/`](../src/frontend/components/) — what it **looks like**.
- The `prefers-reduced-motion`, `:focus-visible`, and contrast floor rules.
- Which surface directions (01, 02, 03) are in v1 vs reserved.

### What this ADR does **not** own

- Vue component file layout, props, stores, routing, API client — [ADR-008](adr-008-frontend-components.md).
- Agent voice, tone, and message content (the three personalities as *text*) — [ADR-001](adr-001-conversational-agent.md).
- HTTP shape feeding the UI — [ADR-007](adr-007-backend-api.md).
- PWA install manifest, service worker scope — [ADR-003](adr-003-architecture-overview.md).

### Review rules (a PR violates this ADR if any of the following is true)

1. It introduces a raw color literal — `#hex`, `rgb()`, or `hsl()` — outside `tokens.css`.
2. It introduces a hard-coded pixel value for spacing, radius, or font size in a component. Use `var(--space-*)`, `var(--radius-*)`, `var(--text-*)`.
3. It uses a font family other than `var(--font-display)`, `var(--font-body)`, or `var(--font-mono)`.
4. It suppresses `:focus-visible` or overrides `--shadow-violet` on focus without an ADR amendment.
5. It adds motion longer than `--dur-page` (400ms) without documenting why, or ignores `prefers-reduced-motion`.
6. It adds a fifth accent theme or fourth bubble treatment — propose an amendment first.
7. It builds Direction 02 or Direction 03 surfaces in v1 without an amendment.
8. It adds a new component whose visual spec does not exist in `src/frontend/` — add the reference prototype first, then the Vue port.

### How to add to this ADR

1. Update `tokens.css` and, if applicable, `app.css` in [`src/frontend/`](../src/frontend/) with the reference prototype.
2. Amend the relevant subsection above.
3. If the change expands ownership (e.g., adds animation choreography), declare it in the Owns / Does-not-own lists.
