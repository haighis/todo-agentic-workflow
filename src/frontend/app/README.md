# src/frontend/app — Violet Vue PWA

The production frontend. Vue 3 + Vite + TypeScript + Pinia + Vue Router + `vite-plugin-pwa` + vue-query + Vitest.

Visual reference: the React/Babel prototype at [`../`](..) (sibling of this folder). Tokens are imported from [`../styles/`](../styles/).

## Scripts

| Script | What it does |
|---|---|
| `npm run dev` | Vite dev server on :5173 |
| `npm run build` | `vue-tsc -b && vite build` — production bundle to `dist/` |
| `npm run preview` | Serve the built bundle for a sanity check |
| `npm run lint` | ESLint (flat config) on `.ts`, `.tsx`, `.vue` |
| `npm run format` | Prettier on everything |
| `npm run typecheck` | `vue-tsc --noEmit` |
| `npm run test` | Vitest in jsdom |
| `npm run gen-api` | Regenerate the typed API client from the backend's `swagger.json` (stub until Sprint 2) |

## Layout

```
src/frontend/app/
  src/
    api/              HTTP client + later-generated types
    router/           Vue Router config
    stores/           Pinia stores
    views/            Routed top-level components
    App.vue, App.test.ts, main.ts
  scripts/            Dev helpers (gen-api stub)
  public/             Static assets copied to dist/ (PWA icons, favicon)
  vite.config.ts      Build config (Vue + PWA plugin)
  vitest.config.ts    Test config (jsdom + Vue plugin)
  eslint.config.js    Flat config
```

Wider plans:
- [Design/implementation/plan-003-architecture-overview.md](../../Design/implementation/plan-003-architecture-overview.md) — scaffold (Phase 3)
- [Design/implementation/plan-004-visual-design.md](../../Design/implementation/plan-004-visual-design.md) — tokens + components
- [Design/implementation/plan-008-frontend-components.md](../../Design/implementation/plan-008-frontend-components.md) — full component set
