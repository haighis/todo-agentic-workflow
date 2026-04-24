# Violet design system

Quick orientation for anyone adding UI to the Vue app. The long-form
rationale lives in `Design/adr-004-visual-design.md`; this file is the
implementation-level cheatsheet.

## 1. Token rule

**Every color, spacing, radius, type-size, shadow, and duration must be
expressed as a `var(--*)` reference.** Raw `#hex`, `rgb()`, `rgba()`,
`hsl()`, and `hsla()` literals are **only** legal inside
`src/styles/tokens.css`. Stylelint enforces this via
`.stylelintrc.cjs`:

```js
rules: {
  'color-no-hex': true,
  'color-named': 'never',
  'function-disallowed-list': ['rgb', 'rgba', 'hsl', 'hsla'],
}
```

`src/styles/tokens.css` is the single source of truth. Add a token
there first, then reference it from the component sheet. If stylelint
rejects your change, it is doing its job — move the literal into a
token rather than adding an override.

## 2. How to add a component

Follow the ADR-004 review rule 8 ("prototype-first") workflow:

1. **Prototype it in the React reference app at `src/frontend/`.** That
   surface owns the visual spec. Open `src/frontend/Violet Todo.html`
   in a browser and iterate against the Babel-standalone JSX until
   the component looks right at 4 accents × 3 bubble treatments.
2. **Port it to `src/frontend/app/src/components/<tier>/`** where
   `<tier>` is one of:
   - `primitives/` — visual atoms (button, pill, chip, icon-btn, kbd, app-mark).
   - `composites/` — small compositions (bubble, task row, card, composer, list section).
   - `shells/` — page-level layout skeletons (mobile shell, tab bar, desktop grid).
   - `dev/` — developer surfaces that never ship to production (tweaks panel).
3. **Port the styles to `src/frontend/app/src/styles/components/<slug>.css`.**
   Keep the file scoped to a single component; copy the class names
   verbatim from the prototype so `body[data-accent=…]` and
   `body[data-bubble=…]` overrides apply without the Vue shell knowing
   about them.
4. **Register the CSS in `src/main.ts`** in the import block that runs
   after tokens/base/focus. Order matters only when two component
   sheets legitimately share a class; otherwise, keep the list
   alphabetical inside each phase block.
5. **Write a Vitest** in a sibling `.test.ts`. Cover: class-name
   preservation (`.toContain`), slot rendering, event emission,
   keyboard behaviour if any. See `src/components/primitives/*.test.ts`
   for the template.
6. **Leave a top-of-file comment** pointing at the prototype source
   (`// Port of .foo-bar from src/frontend/styles/app.css:NNN–MMM.`).

## 3. Showcase route

The `/_/showcase` Vite route renders every primitive + composite under
a 4×3 accent × bubble matrix and offers a side-by-side iframe toggle
against `src/frontend/Violet Todo.html`. It is **dev-only** — the
route registration in `src/router/index.ts` is gated behind
`import.meta.env.DEV || import.meta.env.VITE_SHOW_TWEAKS === '1'` and
tree-shakes out of `vite build`.

To open it locally:

```sh
cd src/frontend/app
npm run dev
# visit http://localhost:5173/_/showcase
```

Check the "Side-by-side with prototype" box to open the reference HTML
in an iframe. Walk the grid top-to-bottom and eyeball for 1px-tolerance
deviations; file anything outside that window as a follow-up issue.

## 4. Contrast test

A Vitest harness in `src/styles/contrast.test.ts` parses `tokens.css`
via the `oklch` conversion helper and asserts every `--fg-N` / accent
pair clears WCAG 2.1 AA (4.5:1 body, 3:1 large text). Run with:

```sh
cd src/frontend/app
npm test -- contrast
```

If a token change drops any pair below the floor, the test fails and
the change is rejected at CI time.

## 5. Accent + bubble persistence

`src/composables/usePreferences.ts` exposes two reactive refs:

```ts
const { accent, bubble } = usePreferences()
// accent.value ∈ {'violet','clay','moss','wheat'}
// bubble.value ∈ {'editorial','card','minimal'}
```

Reading returns the current value; writing persists to `localStorage`
under `violet_accent` / `violet_bubble` and updates
`document.body.dataset.{accent,bubble}` which triggers the
corresponding `body[data-accent=…]` / `body[data-bubble=…]` CSS
overrides. `usePreferences()` is idempotent — multiple callers share
the same refs, so writing from the TweaksPanel reflows every
subscriber in the tree.

`main.ts` calls `usePreferences()` **before** `app.mount()` so the
body attributes are present during the first paint — no FOUC.

## 6. References

- Prototype surface (read-only visual spec): `src/frontend/` (repo root).
- This design-system doc: `src/frontend/app/src/styles/design-system.md`.
- ADR: `Design/adr-004-visual-design.md`.
- Implementation plan: `Design/implementation/plan-004-visual-design.md`.
