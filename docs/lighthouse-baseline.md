# Lighthouse baseline — plan-004 T40 (DEFERRED)

**Status:** deferred. Requires a live dev server + a Chromium instance
to run Lighthouse against. Capture the numbers below once the harness
is in place and link this file from ADR-004 §6.

## Target

ADR-004 success criterion #4: **accessibility ≥ 90** on both mobile and
desktop profiles.

## Scores to capture

Run Lighthouse against `http://localhost:5173/_/showcase` (the route
that renders every component, so regressions surface here first).

| Profile | Accessibility | Performance | Best-practices |
| --- | --- | --- | --- |
| Mobile | _(target ≥ 90)_ | _(capture)_ | _(capture)_ |
| Desktop | _(target ≥ 90)_ | _(capture)_ | _(capture)_ |

## How to run

```sh
cd src/frontend/app
npm run build
npm run preview -- --port 4173
# In another shell:
npx lighthouse http://localhost:4173/_/showcase \
  --preset=desktop \
  --output=json --output-path=lighthouse-desktop.json
npx lighthouse http://localhost:4173/_/showcase \
  --form-factor=mobile \
  --output=json --output-path=lighthouse-mobile.json
```

Record the three category scores + the font-load cost (Largest
Contentful Paint, Total Blocking Time) so ADR-004 §6's "self-host
fonts?" decision has data to point at.

## Fail conditions

- **Accessibility < 90** on either profile — fix before marking plan-004
  done. Likely culprits: missing `aria-label`, focus-visible
  overridden, color contrast regression in tokens.
- **Performance < 60 on mobile** — surface as a follow-up issue;
  likely culprits: Google-Fonts blocking render, unoptimised CSS
  bundle, lazy-loading missing on the showcase route.

## Follow-ups

Once scores are captured, paste them into this file and link it from
`Design/adr-004-visual-design.md` §6.
