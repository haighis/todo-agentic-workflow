# Implementation Plan — ADR-008: Frontend Components

**ADR:** [adr-008-frontend-components.md](../adr-008-frontend-components.md)
**Depends on plans for:** ADR-003 (Vite/TS project scaffold, CI, dev conventions), ADR-004 (Violet design tokens, Tailwind config, typography, bubble/accent themes, icon set port), ADR-006 (cookie session shape, `/auth/login/{provider}` endpoints, `/api/v1/me` contract), ADR-007 (OpenAPI spec, ProblemDetails shape, `X-Correlation-Id`/`X-Idempotency-Key` conventions, SSE event grammar for chat), ADR-001 (tool-call event names, agent voice copy, language catalog), ADR-002 (notification-preferences payload shape)
**Feeds into plans for:** none (frontend is a leaf in the ADR graph; downstream consumers are QA/release plans, not other ADRs)

## Scope recap

Port the React/JSX visual prototype in `src/frontend/` to a production Vue 3 + Vite SPA that is the user's entire experience of Violet. This plan owns the Vue component tree, the Pinia UI-state stores, the Vue Router configuration with its auth guard, the generated TypeScript-Axios client and the hand-written wrapper around it, the SSE streaming chat composable, the `vite-plugin-pwa` install shell, the `vue-i18n` scaffold, and the accessibility primitives (focus management, live regions, skip link). **Voice / `SpeechRecognition` is out of scope** until an ADR explicitly reinstates it. It does **not** own visual tokens/typography/bubble themes (ADR-004), API contract shape (ADR-007), agent copy or tool grammar (ADR-001), or notification dispatch (ADR-002). The bar is visual parity with `src/frontend/` on mobile and desktop (excluding removed speech UI) while respecting every Compliance & Review rule in ADR-008.

## Deliverables

- Vue 3 + Vite + TS project under `src/frontend/` with strict mode, Pinia, Vue Router, vue-query, Tailwind, `vite-plugin-pwa`, `vue-i18n`, Vitest, Playwright
- Generated TypeScript-Axios client at `src/api/generated/` (regeneration script, checksum guard in CI)
- Hand-written `src/api/apiClient.ts` wrapper: `withCredentials`, correlation-id, idempotency-key, ProblemDetails→`ApiError`, retry policy, 401 handler
- `src/api/sseClient.ts` — `fetch` + `ReadableStream` POST-SSE reader
- Pinia stores: `useAuthStore`, `useUIStore`, `useChatStore`, `useFiltersStore`, `useNotificationPrefsStore`
- Vue Router config with `RequireAuth` / `AnonymousOnly` guards and `returnUrl` round-trip
- Presentational primitives: `Button`, `Input`, `Badge`, `Checkbox`, `Chip`, `Spinner`, `Toast`, `Modal`, `Sheet`
- Presentational todo/chat/goal leaves: `TodoItem`, `TodoCheckbox`, `PriorityBadge`, `DueDateChip`, `DeferralHint`, `TodoItemMenu`, `MessageBubble`, `ToolCallIndicator`, `SidebarListItem`, `SidebarGoalItem`, `ChannelToggle`, `QuietHoursPicker`
- Container views: `TodayView`, `TodoListView`, `GoalView`, `WeeklyReviewWizard`, `NotificationPreferencesView`, `ProfileView`, `LoginView`, `OAuthErrorView`, `NotFoundView`
- `AppShell`, `AppSidebar`, `ChatDock` with responsive three-column ↔ sheet/bottom-composer behavior
- Composables: `useChatStream`, `useIdempotencyKey`, `useBreakpoint`, `useFocusTrap` (`useVoiceCapture` **removed** — not shipped)
- PWA manifest + icons + `NetworkFirst` service-worker strategy for `/api/*` GETs
- `vue-i18n` scaffold with English catalog keyed for every UI string
- Accessibility: skip-to-content, axe-core Playwright check, keyboard-walkthrough manual test helper
- Vitest render tests for every presentational component; Playwright E2E for the four headline flows

## Tasks

### Phase 1 — Scaffold & plumbing

- [ ] **T1** — Create `src/frontend/` with `npm create vite@latest -- --template vue-ts`, enable `strict: true` + `noUncheckedIndexedAccess` in `tsconfig.json`, commit an `.nvmrc` and an `.editorconfig`, wire the root `package.json` workspace entry if ADR-003's scaffold plan uses one
- [ ] **T2** — Install and configure Tailwind CSS; wire ADR-004's token CSS (consumed from the shared design-tokens package produced by ADR-004's plan) so `var(--violet-600)`, `var(--clay-500)`, etc. resolve in components; add `prefers-color-scheme` dark-mode class toggle driven by `useUIStore`
- [ ] **T3** — Install `vite-plugin-pwa`; write `vite.config.ts` with `registerType: 'autoUpdate'`, a manifest (name, short_name, icons from the design package, theme_color, background_color), and a `NetworkFirst` runtime-cache rule for `^/api/.*` GETs only — explicitly no Background Sync plugin
- [ ] **T4** — Install Pinia, Vue Router 4, Axios, `@tanstack/vue-query`, `@headlessui/vue`, `vue-i18n@9`; register them in `src/main.ts`; add a `QueryClient` with sensible defaults (`staleTime: 30s`, `retry: 2`, `refetchOnWindowFocus: true`)
- [ ] **T5** — Configure Vitest with `jsdom` + `@vue/test-utils`; add a `tests/setup.ts` that registers the i18n plugin with a stub catalog and the Pinia test pinia factory; add the first smoke test (`App.vue` mounts)
- [ ] **T6** — Configure Playwright with a `webServer` running `vite preview` against a built bundle, a `baseURL`, and a custom fixture that seeds a signed-in session cookie via a test-only backend hook (the hook itself is out of scope — contract with ADR-006's plan)
- [ ] **T7** — Wire CI: `typecheck`, `lint` (ESLint + `@vue/eslint-config-typescript`), `test:unit`, `test:e2e`, and a `build` step that publishes the dist artifact; fail the job on any step

### Phase 2 — API client, router, stores

- [ ] **T8** — Add `scripts/generate-api.mjs` that runs `openapi-generator-cli` (typescript-axios template) against the spec URL/path produced by ADR-007's plan, writes into `src/api/generated/`, and computes a checksum file; add a CI step that regenerates and diffs — fail on mismatch
- [ ] **T9** — Write `src/api/apiClient.ts`: Axios instance with `withCredentials: true`, request interceptors that attach `X-Correlation-Id` (UUIDv4 per tab, stored in `sessionStorage`) and a conditional `X-Idempotency-Key` when the call site sets a flag, response interceptor that parses ProblemDetails into a typed `ApiError` class (exported) and re-throws
- [ ] **T10** — Add `ApiError` retry policy in the Axios client: up to 2 retries on 502/503/504 for GET/PUT/DELETE, plus POSTs that carry an idempotency key; jitter 100–400 ms; a single 401 handler that calls `useAuthStore.signOut()` and redirects to `/login?returnUrl=...`
- [ ] **T11** — Write `src/api/sseClient.ts` — a POST-capable SSE reader using `fetch` + `response.body.getReader()` + a `TextDecoder` stream; parse SSE framing (`event:`, `data:`, `id:`, blank-line boundary); expose an async iterator `for await (const evt of streamPost(url, body, { signal }))`; include abort-via-`AbortController`
- [ ] **T12** — Port the icon set from `src/frontend/components/icons.jsx` to `src/components/icons/` as individual Vue SFCs (one file per icon, `<script setup lang="ts">`, accept `size` + class), so every other component can import them by name
- [ ] **T13** — Implement `useAuthStore` (currentUser, isLoading, `fetchMe()`, `signOut()`) and `useUIStore` (theme, sidebarOpen, chatDockOpen, activeModalId, per-operation loading flags keyed by operation name) with Pinia; persist `theme`, `sidebarOpen`, `chatDockOpen`, and the language choice via `pinia-plugin-persistedstate` scoped to those keys only
- [ ] **T14** — Implement `useFiltersStore` (active filter, sort, search) with URL-query-param sync — a composable `useFiltersQuerySync(route, router)` that reads on mount and writes on change without stacking history entries
- [ ] **T15** — Implement `useChatStore` (activeConversationId, inFlightSSEState: `idle | streaming | toolCall | done | error`, partialAssistantBuffer, selectedLanguage defaulting to `navigator.language`) — pure state + actions; **no server-entity arrays** (conversations/messages live in vue-query caches)
- [ ] **T16** — Implement `useNotificationPrefsStore` (optimistic local copy + dirty flag + `revert()`); consumed only by `NotificationPreferencesView`
- [ ] **T17** — Implement `src/router/index.ts` with every route in ADR-008's table; write `RequireAuth` guard that reads `useAuthStore.currentUser`, lazy-fetches `/api/v1/me` on first hit, and on 401 redirects to `/login?returnUrl=<encoded>`; write `AnonymousOnly` guard for `/login` + `/login/error`
- [ ] **T18** — Write `vue-i18n` scaffold: `src/i18n/index.ts`, `src/i18n/locales/en.json` keyed by dotted path (e.g., `today.header.title`, `chat.composer.placeholder`); add an ESLint rule forbidding raw string literals in `<template>` text nodes (`@intlify/vue-i18n`)

### Phase 3 — Presentational primitives & leaves

- [ ] **T19** — Port `Button`, `Input`, `Badge`, `Checkbox`, `Chip`, `Spinner` primitives to `src/components/ui/` consuming ADR-004 tokens; every primitive exposes a `disabled`/`loading` state, a visible focus ring, ≥ 44×44 px touch targets, and `aria-*` passthrough
- [ ] **T20** — Port `Modal.vue` and `Sheet.vue` using `@headlessui/vue`'s `Dialog`; wire a `useFocusTrap` composable; Esc closes; focus restores to trigger; Modal body is scrollable, background locked
- [ ] **T21** — Port `Toast.vue` + `useToast()` composable rendered into a `role="status"` live region mounted once in `AppShell`
- [ ] **T22** — Port `TodoCheckbox`, `PriorityBadge`, `DueDateChip`, `DeferralHint`, `TodoItemMenu` as pure presentational SFCs (props in, events out; no stores, no API); include Vitest snapshot + interaction tests
- [ ] **T23** — Port `TodoItem.vue` as a composition of the five leaves above; emits `toggle`, `edit`, `defer`, `delete`; verify it never imports a store
- [ ] **T24** — Port `SidebarListItem.vue`, `SidebarGoalItem.vue`, `AddListInline.vue`; Vitest tests covering keyboard activation and `aria-current` on the active route
- [ ] **T25** — Port `MessageBubble.vue` (role: user / assistant / tool) and `ToolCallIndicator.vue`; bubble themes are ADR-004's concern — consume the token class names, don't redefine colors; assistant bubbles render into an `aria-live="polite"` region (the region itself is at the list level, not per bubble)
- [ ] **T26** — Port `TextInput.vue` and `LanguageSelector.vue` for the composer ( **`VoiceButton` / mic removed** from shipping scope)
- [ ] **T27** — Port `ChannelToggle`, `QuietHoursPicker`, `TestDeliveryButton` as presentational leaves keyed off the `useNotificationPrefsStore` shape

### Phase 4 — Shell, sidebar, chat dock

- [ ] **T28** — Build `AppShell.vue`: three-column CSS grid on `≥ 1024px`, two-column on `768–1023px`, single-column on `< 768px` (drives `Sidebar` into a `Sheet` and `ChatDock` into a bottom composer); skip-to-content link is the first focusable element; `<RouterView>` in the main pane with a named `default` slot
- [ ] **T29** — Build `AppSidebar.vue`: fetches lists + goals via vue-query, renders `SidebarListItem`/`SidebarGoalItem`/`AddListInline`, settings/profile links at the bottom; closes the sheet on route change on mobile
- [ ] **T30** — Build `ChatDock.vue`: always-on when authenticated, collapsible via `useUIStore.chatDockOpen`, houses `ConversationList` (collapsed picker), `MessageList`, and `Composer`; on mobile focuses the composer into a full-screen sheet; persistence across route changes via mounting in `AppShell`, not any route
- [ ] **T31** — Build `ConversationList.vue` and `MessageList.vue` as containers that read from vue-query caches keyed by conversation id; `MessageList` auto-scrolls to bottom on new tokens unless the user has scrolled up (common chat gotcha — track `isAtBottom`)
- [ ] **T32** — Write `useChatStream` composable: calls `sseClient.streamPost` for `POST /api/v1/conversations/:id/messages`; handles `token`/`tool_call`/`tool_result`/`done`/`error` events per ADR-001's grammar; optimistically appends the user message, appends streamed tokens into the in-flight assistant buffer, on `done` finalizes + `queryClient.invalidateQueries` for todos/goals/today; on `error`/abort rolls back the optimistic user message and surfaces an `ApiError` toast
- [ ] **T33** — Wire `sendMessage` on `useChatStore` to `useChatStream`; cancel the existing stream (`AbortController.abort()`) when the user sends a new message or navigates away (cleanup in `onBeforeUnmount`)
- [ ] **T34** — ~~Write `useVoiceCapture` composable~~ **CANCELLED** (speech-to-text removed; delete any residual references in PRs)

### Phase 5 — Views (containers)

- [ ] **T35** — Build `TodayView.vue` at route `/today`: `TodayHeader` with one-tap prompts ("Plan my week", etc. — copy from ADR-001) that dispatch into the chat dock via `useChatStore.sendMessage`; three `TodoSection`s (overdue, due today, agent suggestions) fed by three vue-query queries; skeleton state, empty state, 5xx-retry toast
- [ ] **T36** — Build `TodoListView.vue` at `/lists/:listId` and `/inbox` (listId null sentinel): `FilterBar` bound to `useFiltersStore`; vue-query key includes filter + sort + search; `TodoItem` actions dispatch optimistic mutations (toggle complete, defer, edit title) with rollback on error; delete triggers confirmation modal (no optimism for high-stakes)
- [ ] **T37** — Build the `/lists/:listId/todos/:todoId` detail panel variant of `TodoListView` — a right-side panel on desktop, a sheet on mobile, populated by a `useQuery` on the todo id; edits are optimistic, delete uses confirmation
- [ ] **T38** — Build `GoalView.vue` at `/goals/:goalId`: `GoalHeader`, `GoalDecomposeButton` that `POST`s `/goals/{id}/decompose` with an idempotency key; while pending, button shows per-operation spinner (never global); on success the resulting todos appear in the `TodoSection` via query invalidation
- [ ] **T39** — Build `WeeklyReviewWizard.vue` at `/review`: multi-step wizard (wins, overdue, intentions); per-step progress; back/next keyboard shortcuts; final step posts the review and navigates to `/today`; abandoned progress stored in `useUIStore` by wizard step so the user can resume
- [ ] **T40** — Build `NotificationPreferencesView.vue` at `/settings/notifications`: loads prefs via vue-query, copies into `useNotificationPrefsStore` for edit, `Save` calls the update mutation; `TestDeliveryButton` fires the send-test endpoint per channel; errors surface as form-field + toast
- [ ] **T41** — Build `ProfileView.vue` at `/settings/profile`: display name (editable), time zone (select from IANA list), sign-out button that calls `useAuthStore.signOut()`
- [ ] **T42** — Build `LoginView.vue` at `/login` and `OAuthErrorView.vue` at `/login/error`: primary link to `/auth/login/Auth0` (Google enabled in Auth0); error view renders the ProblemDetails fields surfaced by the callback; `NotFoundView.vue` at `*` with a link home

### Phase 6 — Polish, a11y, PWA, E2E

- [ ] **T43** — Add per-view axe-core assertions in Playwright for every container view; fail the E2E job on any violation
- [ ] **T44** — Write Playwright E2E flows: (a) sign-in → land on Today → send a chat message → stream → todo appears; (b) toggle a todo complete on `/lists/:listId` with optimistic UI + rollback on injected 500; (c) weekly-review wizard end-to-end; (d) 401 mid-session redirects to `/login?returnUrl=`; record traces on failure
- [ ] **T45** — Lighthouse CI step against the built PWA; gate PR on PWA ≥ 90, Accessibility ≥ 95, Performance ≥ 80 (desktop profile) and ≥ 70 (mobile profile)
- [ ] **T46** — Visual-parity check: capture Playwright screenshots at 390×820 (mobile) and 1440×900 (desktop) of the `/today`, `/lists/:listId`, `/review`, chat-dock-open-and-streaming states; commit baselines; diff threshold 1% against the React prototype rendered states captured from `src/frontend/` (or against the agreed ADR-004 reference renders — whichever that plan blesses)
- [ ] **T47** — Wire a `/diagnostics` (non-routed, dev-only) panel behind `import.meta.env.DEV` that dumps current store state, the active correlation id, the in-flight SSE state, and the vue-query cache — removed from the production bundle by Vite's dead-code elimination
- [ ] **T48** — Final sweep: grep for `outline: none` without a replacement ring, for raw string literals in templates (beyond the lint rule), for any store imports in files under `src/components/ui/` or the presentational leaves list, for any hand-edit in `src/api/generated/`; fix or document exemptions

## Done when

- [ ] All tasks above complete
- [ ] ADR's Compliance & Review rules hold: no hand-edits to `src/api/generated/`; no server entities in Pinia; no global loading spinner or app-wide error banner; no suppressed focus rings; no color-only status signals; no Background Sync; every UI string is an i18n key
- [ ] Visual parity with `src/frontend/` prototype verified at 390×820 (mobile) and 1440×900 (desktop) for Today, List, Review, and the Chat Dock states (with and without the composer focused, mid-stream)
- [ ] Lighthouse PWA ≥ 90 and Accessibility ≥ 95 on the built bundle
- [ ] All four tab-bar routes (`/chat` via ChatDock, `/today`, `/review`, `/inbox` as Reach-adjacent) reachable via keyboard alone, with screen-reader walkthrough recorded in the PR description for each new view
- [ ] axe-core passes on every container view in Playwright
- [ ] SSE chat: tokens stream into an `aria-live="polite"` region; abort cancels the stream and rolls back the optimistic user message; `done` invalidates the correct vue-query caches
- [ ] No `SpeechRecognition` / mic in the client (typing-only; no server-side voice fallback)
- [ ] 401 mid-session routes through the single handler and preserves `returnUrl`; cookie auth works end-to-end with `withCredentials: true`
- [ ] Generated API client regeneration is idempotent in CI (checksum matches); breaking spec changes fail the build until the client is regenerated
