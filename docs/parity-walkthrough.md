# Pixel-parity walkthrough — plan-004 T37 (DEFERRED)

**Status:** deferred. Requires a human running `npm run dev`, walking
`/_/showcase` side-by-side with `src/frontend/Violet Todo.html`, and
filing issues for anything outside a 1px tolerance.

**How to run it:**

```sh
cd src/frontend/app
npm run dev
# In one window: http://localhost:5173/_/showcase
# Click the "Side-by-side with prototype" toggle and walk the grid.
```

For each component below, step through all twelve accent × bubble cells
(violet/clay/moss/wheat × editorial/card/minimal). Note any deviation
outside a 1px tolerance as a GitHub issue tagged `plan-004-parity`.

## Checklist — Phase 3 primitives (T14–T19)

- [ ] T14 — `Button` primary / ghost / accent
- [ ] T15 — `Pill` neutral / accent / danger / moss
- [ ] T16 — `SuggestChip`
- [ ] T17 — `IconButton`
- [ ] T18 — `Kbd`
- [ ] T19 — `AppMark` sm / md

## Checklist — Phase 4 composites (T20–T31)

- [ ] T20 — `BubbleAgent`
- [ ] T21 — `BubbleUser`
- [ ] T22 — `DateSeparator`
- [ ] T23 — `TaskInline` (incomplete + done states)
- [ ] T24 — `TaskRow` (incomplete + done states)
- [ ] T25 — `ListSection`
- [ ] T26 — `MobileComposer`
- [ ] T27 — `DesktopComposer`
- [ ] T28 — `NudgeCard` plain + tinted
- [ ] T29 — `NudgeScroll`
- [ ] T30 — `RailCard` plain + tinted
- [ ] T31 — `ReviewScreen` (`VoiceModal` removed from the product; no parity check)

## Checklist — Phase 5 shells (T32–T34)

- [ ] T32 — `MobileShell` (top strip + scroll + tab-bar slot, safe-area padding)
- [ ] T33 — `TabBar` (active indicator, aria-current)
- [ ] T34 — `DesktopShell` (240px · 1fr · 320px grid, sidebar + main + rail)

## Reporting

For each deviation, open an issue with:

1. Component + matrix cell (e.g. "NudgeCard tinted under clay × card").
2. Side-by-side screenshots (showcase vs prototype).
3. Measured pixel delta.
4. Suspected token / class.

Close out this walkthrough by ticking every box above or linking the
follow-up issue that tracks the deviation. Only after every item is
resolved should plan-004 Phase 5 be marked complete.
