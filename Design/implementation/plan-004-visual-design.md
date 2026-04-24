# Implementation Plan — ADR-004: Visual Design System

**ADR:** [adr-004-visual-design.md](../adr-004-visual-design.md)
**Depends on plans for:** ADR-003 (Architecture Overview — provides the Vue 3 + Vite scaffold, entry point, and PWA shell the tokens/styles import into)
**Feeds into plans for:** ADR-008 (Frontend Components — consumes the themed Vue SFCs, CSS modules, and accessibility primitives produced here), ADR-001 (Conversational Agent — consumes chat-bubble shells), ADR-002 (Notifications — consumes nudge-card shell)

## Scope recap

Port the "Violet" visual prototype at `src/frontend/` (React/JSX + Babel-standalone + CDN) into a production-ready, framework-neutral design layer consumed by the Vue 3 + Vite app scaffolded by ADR-003. This plan covers moving `tokens.css` and `app.css` in without modification, splitting `app.css` into componentized CSS files, building a one-to-one set of Vue SFC shells with identical class names and DOM shape, wiring the four `data-accent` themes and three `data-bubble` treatments via `localStorage`-backed preferences, and installing the accessibility guardrails (focus ring, reduced-motion, contrast floor, semantic headings, token-only lint rule). It explicitly does not cover stores, routing, API wiring, or agent content — those belong to ADR-008 and ADR-001.

## Deliverables

- `src/styles/tokens.css` — verbatim port of `src/frontend/styles/tokens.css` (oklch palette, Fraunces/Inter Tight/JetBrains Mono, spacing/radii/shadow/motion tokens, `:focus-visible` rule, `prefers-reduced-motion` block).
- `src/styles/base.css` — reset, `html`/`body` defaults, semantic `h1`–`h5`/`p`/`.lead`/`.small`/`.caption`/`.eyebrow`/`code`/`a`/`::selection` styles (extracted from `tokens.css` base layer).
- `src/styles/themes/accents.css` — the four `body[data-accent="..."]` blocks (violet / clay / moss / wheat).
- `src/styles/themes/bubbles.css` — the three `body[data-bubble="..."]` overrides (editorial / card / minimal).
- `src/styles/components/*.css` — one file per primitive/composite component (task-row, task-inline, pill, suggest-chip, bubble-agent, bubble-user, composer, tab-bar, nudge-card, rail-card, review-screen, desk-layout, icon-btn, btn, tweaks-panel, kbd). **`voice-modal.css` / `VoiceModal` removed** from the shipped app.
- `src/composables/usePreferences.ts` — `localStorage`-backed (`violet_accent`, `violet_bubble`) reactive accent + bubble preference hook; writes the `data-accent` / `data-bubble` attributes to `document.body`.
- `src/components/primitives/` — Vue SFC shells: `Pill.vue`, `SuggestChip.vue`, `IconButton.vue`, `Button.vue`, `Kbd.vue`.
- `src/components/chat/` — `BubbleAgent.vue`, `BubbleUser.vue`, `DateSeparator.vue`, `Composer.vue` ( **`VoiceModal` removed** ).
- `src/components/tasks/` — `TaskRow.vue`, `TaskInline.vue`.
- `src/components/nav/` — `TabBar.vue`, `DesktopSidebar.vue`.
- `src/components/cards/` — `NudgeCard.vue`, `RailCard.vue`.
- `src/components/layout/` — `DesktopShell.vue` (`.desk` grid), `MobileShell.vue` (top strip + scroll + tab bar), `ReviewScreen.vue`.
- `src/components/dev/TweaksPanel.vue` — runtime accent/bubble toggle (dev-only, gated by env flag; retains the prototype's tweaks UI for design QA).
- `src/showcase/` — Storybook-like Vite route (e.g. `/_/showcase`) that renders every primitive + composite against all four accents and all three bubble treatments; used as the pixel-parity check surface against `src/frontend/Violet Todo.html`.
- `eslint` + `stylelint` rules — `declaration-property-value-disallowed-list` forbidding raw hex / `rgb()` / `hsl()` / `px` literals for spacing/radius/font-size outside `tokens.css`.
- `docs/design-system.md` — short README in `src/styles/` explaining the token-only rule, how to add a component, and the showcase route.

## Tasks

### Phase 1 — Foundation port (tokens, fonts, base)

- [ ] **T1** — Create `src/styles/tokens.css` by copying `src/frontend/styles/tokens.css` verbatim; verify the `@import` Google Fonts URL fetches Fraunces (opsz 9..144, wghts 400/500/600/700), Inter Tight (400/500/600/700), and JetBrains Mono (400/500) with `display=swap`.
- [ ] **T2** — Extract the base-layer rules at the bottom of `tokens.css` (`html`, `h1`–`h5`, `p`/`.body`, `.lead`, `.small`/`small`, `.caption`, `.eyebrow`, `code`/`kbd`/`.mono`, `a`, `::selection`, `:focus-visible`, `prefers-reduced-motion`) into `src/styles/base.css`; leave only custom-property declarations and the `@import` in `tokens.css`.
- [ ] **T3** — Create `src/styles/themes/accents.css` by porting the four `body[data-accent="violet|clay|moss|wheat"]` blocks from `src/frontend/styles/app.css` lines 18–50 unchanged.
- [ ] **T4** — Create `src/styles/themes/bubbles.css` by porting the `body[data-bubble="editorial|card|minimal"]` overrides from `src/frontend/styles/app.css` lines 333–361 unchanged.
- [ ] **T5** — Wire `main.ts` to import `./styles/tokens.css`, `./styles/base.css`, `./styles/themes/accents.css`, `./styles/themes/bubbles.css` in that order before the Vue app mounts; set `document.body.dataset.accent = 'violet'` and `document.body.dataset.bubble = 'editorial'` as defaults.
- [ ] **T6** — Add a Lighthouse/axe baseline script (`npm run audit`) that runs against `localhost:5173` and writes a JSON report; capture the numbers for fonts-as-`@import` so future self-hosting decision (ADR-004 §6) has a reference.

### Phase 2 — Preferences, theming mechanics, accessibility guardrails

- [ ] **T7** — Implement `src/composables/usePreferences.ts` exposing `accent: Ref<'violet'|'clay'|'moss'|'wheat'>` and `bubble: Ref<'editorial'|'card'|'minimal'>`, persisted under `localStorage` keys `violet_accent` / `violet_bubble`; side-effects update `document.body.dataset.accent` / `dataset.bubble`.
- [ ] **T8** — Add a `<App>` setup-block `watchEffect` that reads `usePreferences()` and applies values on mount so reload restores the user's choice before first paint (set attributes in `main.ts` before `createApp().mount()` to avoid FOUC).
- [ ] **T9** — Add a `stylelint` config with `declaration-property-value-disallowed-list` forbidding `/^#[0-9a-f]{3,8}$/i`, `rgb(`, `hsl(` in any file under `src/` except `src/styles/tokens.css`; run in CI.
- [ ] **T10** — Add a stylelint rule forbidding raw `px` values on `padding`, `margin`, `gap`, `font-size`, `border-radius`, `width`, `height` properties outside `tokens.css`; require `var(--space-*)` / `var(--text-*)` / `var(--radius-*)`.
- [ ] **T11** — Add an eslint rule (`no-restricted-syntax`) forbidding inline `style="color: #..."` / `style="font-size: ...px"` in Vue templates and JSX; point violators at the token files.
- [ ] **T12** — Add a runtime contrast smoke test (Vitest + `wcag-contrast`) that asserts every `--fg-N` on `--bg` and every accent-themed pair (`--accent-deep` on `--accent-soft`) clears WCAG 2.1 AA (4.5:1 for body, 3:1 for large text); fail the build if a future token change drops below the floor.
- [ ] **T13** — Author `src/styles/components/focus.css` (or fold into `base.css`) documenting the universal `:focus-visible` box-shadow rule and a `.focus-ring-inset` helper for elements inside cards; add a Vitest that asserts `:focus-visible` is not overridden anywhere under `src/components/`.

### Phase 3 — Primitives (PR-sized per file)

- [ ] **T14** — Port `.btn`, `.btn--primary`, `.btn--ghost`, `.btn--accent` from `src/frontend/styles/app.css` lines 840–858 into `src/styles/components/button.css`; author `src/components/primitives/Button.vue` with `variant: 'primary' | 'ghost' | 'accent'` prop; render a `<button type>` and pass the focus-ring through unchanged.
- [ ] **T15** — Port `.pill`, `.pill--accent`, `.pill--danger`, `.pill--moss` from lines 411–440 into `src/styles/components/pill.css`; author `Pill.vue` with `variant` and default slot.
- [ ] **T16** — Port `.suggest-chip` and `.suggest-row` from lines 443–467 into `src/styles/components/suggest-chip.css`; author `SuggestChip.vue` with `@click` event and icon slot.
- [ ] **T17** — Port `.icon-btn` from lines 239–251 into `src/styles/components/icon-button.css`; author `IconButton.vue` (icon slot, `aria-label` required prop, `disabled` support, focus ring intact).
- [ ] **T18** — Port `.kbd` from lines 1181–1189 into `src/styles/components/kbd.css`; author `Kbd.vue` as a `<kbd>` element with slot content.
- [ ] **T19** — Create `src/styles/components/app-mark.css` and an `AppMark.vue` wrapping the `.app-mark` circle (used in `.app-top-left` and `.stage-intro .wordmark-dot`); size prop `sm | md`.

### Phase 4 — Composite components (chat, tasks, cards, review)

- [ ] **T20** — Port `.bubble-agent`, `.bubble-agent-mark`, `.bubble-agent-body`, `.bubble-agent-name`, `.bubble-agent-text` from lines 275–319 into `src/styles/components/bubble-agent.css`; author `BubbleAgent.vue` with slots for `mark`, `name`, and default body; ensure the three `data-bubble` treatments render correctly without modifying the component.
- [ ] **T21** — Port `.bubble-user` from lines 321–331 into `src/styles/components/bubble-user.css`; author `BubbleUser.vue`.
- [ ] **T22** — Port `.date-sep` from lines 264–272 into `src/styles/components/date-separator.css`; author `DateSeparator.vue` taking a formatted-string prop.
- [ ] **T23** — Port `.task-inline`, `.task-inline-top`, `.task-inline-check`, `.task-inline-check.done`, `.task-inline-title`, `.task-inline-meta` from lines 364–409 into `src/styles/components/task-inline.css`; author `TaskInline.vue` with `done: boolean` prop, `title` slot, `meta` slot; shape-cue (filled-disc + check-glyph) required in addition to color for the done state.
- [ ] **T24** — Port `.task-row`, `.task-row-body`, `.task-row-title`, `.task-row-title.done`, `.task-row-meta` from lines 574–590 into `src/styles/components/task-row.css`; author `TaskRow.vue` matching the inline check (T23) for the check glyph and reusing `Pill.vue` for the meta slot.
- [ ] **T25** — Port `.list-view`, `.list-section-h` from lines 548–573 into `src/styles/components/list-view.css`; author `ListSection.vue` with `title`, `count`, and default slot for a stack of `TaskRow`s.
- [ ] **T26** — Port `.composer`, `.composer-inner`, `.composer-input`, `.composer-btn`, `.composer-btn--send` from lines 470–519 into `src/styles/components/composer-mobile.css`; author `MobileComposer.vue` with `v-model`, `@submit`, and a named slot for leading actions (e.g. attach) — **not** a mic; focus-ring on `:focus-within` retained.
- [ ] **T27** — Port `.desk-composer`, `.desk-composer-inner`, `.desk-composer-input`, `.desk-composer-row`, `.desk-composer-hint`, `.desk-composer-actions` from lines 790–838 into `src/styles/components/composer-desktop.css`; author `DesktopComposer.vue` (textarea-based, auto-grow up to `max-height: 120px`).
- [ ] **T28** — Port `.nudge-section`, `.nudge-section-h`, `.nudge-scroll`, `.nudge-card`, `.nudge-card--tinted`, `.nudge-card-label`, `.nudge-card-title`, `.nudge-card-body`, `.nudge-card-foot`, `.nudge-card-btn`, `.nudge-card-btn--primary` from lines 593–681 into `src/styles/components/nudge-card.css`; author `NudgeCard.vue` (`tinted: boolean`, slots: `label`, `title`, `body`, `foot`) and `NudgeScroll.vue` wrapper.
- [ ] **T29** — Port `.rail-card`, `.rail-card--tinted`, `.rail-card-title`, `.rail-card-body`, `.desk-rail`, `.desk-rail-h` from lines 860–904 into `src/styles/components/rail-card.css`; author `RailCard.vue` and `DesktopRail.vue`.
- [ ] **T30** — ~~`VoiceModal` / `voice-modal.css`~~ **CANCELLED** — removed from the product and prototype; do not re-port unless an ADR reinstates speech UI.
- [ ] **T31** — Port `.review-screen`, `.review-eyebrow`, `.review-title`, `.review-quote`, `.review-stats`, `.review-stat`, `.review-stat-n`, `.review-stat-l`, `.review-question-card`, `.review-question`, `.review-question-input` from lines 1015–1104 into `src/styles/components/review-screen.css`; author `ReviewScreen.vue` as a composition layout.

### Phase 5 — Shells, navigation, showcase, parity sign-off

- [ ] **T32** — Port `.app`, `.app-top`, `.app-top-left`, `.app-top-title`, `.app-top-sub`, `.app-top-icons`, `.chat-scroll` from lines 174–261 into `src/styles/components/mobile-shell.css`; author `MobileShell.vue` wrapping a `header` / scroll body / tab-bar slot; mobile Safari safe-area padding applied via `env(safe-area-inset-top/bottom)`.
- [ ] **T33** — Port `.tabbar`, `.tabbar-item`, `.tabbar-item.active` from lines 522–545 into `src/styles/components/tab-bar.css`; author `TabBar.vue` with a `items: { id, label, icon }[]` prop and `v-model:active` two-way binding; active indicator uses `--accent`.
- [ ] **T34** — Port `.desk`, `.desk-side`, `.desk-side-brand`, `.desk-side-brand-name`, `.desk-side-group-label`, `.desk-side-item`, `.desk-side-item.active`, `.desk-main`, `.desk-main-top`, `.desk-main-eyebrow`, `.desk-main-title`, `.desk-chat-scroll` from lines 686–788 into `src/styles/components/desktop-shell.css`; author `DesktopShell.vue` using the three-column grid (`240px 1fr 320px`) with `sidebar`, `main`, `rail` slots.
- [ ] **T35** — Port `.tweaks`, `.tweaks.open`, `.tweaks-h`, `.tweaks-h-title`, `.tweaks-row`, `.tweaks-label`, `.tweaks-opts`, `.tweaks-opt`, `.tweaks-opt.active`, `.tweaks-swatches`, `.tweaks-sw`, `.tweaks-sw.active` from lines 1109–1178 into `src/styles/components/tweaks-panel.css`; author `TweaksPanel.vue` wired to `usePreferences()`; mount only when `import.meta.env.DEV || import.meta.env.VITE_SHOW_TWEAKS === '1'`.
- [ ] **T36** — Build the `/_/showcase` Vite route rendering every primitive and composite under a 4×3 matrix (`violet|clay|moss|wheat` × `editorial|card|minimal`) by cycling `document.body.dataset`; include a "side-by-side with prototype" toggle that opens `src/frontend/Violet Todo.html` in an iframe for pixel comparison.
- [ ] **T37** — Walk the showcase against `src/frontend/Violet Todo.html` and record pixel-parity notes component-by-component; file issues for any deviation outside a 1px tolerance and fix in follow-ups before marking this plan done.
- [ ] **T38** — Verify semantic-HTML mapping: `ReviewScreen` headline renders as `<h1>`, `ListSection` title as `<h3>`, `NudgeCard` title as `<h4>`; add a template-lint check (`vue/require-valid-attribute`) plus a manual pass catching any `<div>`-as-heading regressions.
- [ ] **T39** — Write `src/styles/design-system.md` explaining: token rule, how to add a component (prototype first in `src/frontend/` per ADR-004 review rule 8, then port), where the showcase lives, how to run the contrast test, how accent/bubble persistence works.
- [ ] **T40** — Run Lighthouse (mobile + desktop) against the built app at `/_/showcase`; capture accessibility, performance, best-practices scores; confirm accessibility ≥ 90 and document font-load cost so ADR-004 §6's self-host decision has data.

## Done when

- [ ] All tasks above complete.
- [ ] ADR's Compliance & Review rules hold: no raw hex/`rgb()`/`hsl()` outside `tokens.css` (stylelint green); no hard-coded `px` for spacing/radius/font-size (stylelint green); no font family outside `var(--font-display|body|mono)`; no `:focus-visible` suppression; no animation longer than `--dur-page` without documentation; exactly four accent themes and three bubble treatments; no Direction 02 or Direction 03 surfaces in the build.
- [ ] All four accent themes (violet / clay / moss / wheat) render correctly across every ported component, including headline italics, pill tints, focus ring colour mixing, and chat-bubble agent name color.
- [ ] All three bubble treatments (editorial / card / minimal) render correctly without any component knowing about them — swap happens entirely via `body[data-bubble]`.
- [ ] Accent and bubble choices persist across reload via `localStorage` (`violet_accent`, `violet_bubble`) and apply before first paint (no FOUC).
- [ ] Contrast test passes WCAG 2.1 AA for every `--fg-N` / `--bg-*` pairing and every accent-themed pair.
- [ ] Lighthouse accessibility ≥ 90 on both mobile and desktop audits at `/_/showcase`.
- [ ] `prefers-reduced-motion: reduce` collapses every animation/transition to `0.01ms` (manual check on composer focus ring, tweaks-panel opt hover, and any remaining animated surface).
- [ ] `:focus-visible` applies the `--shadow-violet` ring on every interactive element (buttons, icon-buttons, chips, pills-as-button, inputs, tab-bar items) — verified via keyboard walk-through of the showcase.
- [ ] Semantic HTML mapping holds: `<h1>`–`<h5>` used for the display scale; no `<div>` masquerading as a heading.
- [ ] Showcase matches `src/frontend/Violet Todo.html` within 1px tolerance across primitives and composites; deviations logged and resolved.
- [ ] `src/styles/design-system.md` explains the token rule and the "prototype-first in `src/frontend/`" amendment workflow per ADR-004 review rule 8.
