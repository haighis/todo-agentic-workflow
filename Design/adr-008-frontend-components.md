# ADR-008: Frontend Components

**Status:** Accepted
**Date:** 2026-04-18

## Context

[`features.md`](features.md) makes the chat agent the *primary* surface (Area A), with the classic list/form UI as a deliberate fallback for click-faster-than-talk moments. The frontend must also deliver:

- One-tap prompts and visual cues for overdue/done/active (Area B).
- The weekly review wizard (Area C).
- A notification preferences screen (Area D).
- Google via Auth0 sign-in (Area E).
- PWA install + keyboard + screen-reader accessibility (Area F).

This ADR owns the **shape of the Vue 3 frontend**: component tree, store boundaries, router, API client integration, accessibility minimums. It builds on:

- [ADR-007](adr-007-backend-api.md) — the HTTP contract being consumed (and the SSE chat transport).
- [ADR-006](adr-006-authentication-and-multi-tenancy.md) — the cookie session model the SPA relies on.
- [ADR-001](adr-001-conversational-agent.md) — the agent surfaces this UI exposes (chat panel, goal decomposition trigger; voice/mic input deferred).

It does **not** own:

- API contract (ADR-007).
- LLM provider/model choice or prompt design (ADR-001).
- Notification dispatch (ADR-002).

The pitch's exclusion of offline editing means there is **no service-worker mutation queue, no Background Sync registration, no offline indicator banner driving local writes**. The PWA install is for shell-only convenience.

## Decision

### Stack

- **Vue 3** with the **Composition API** + `<script setup>`.
- **TypeScript** throughout — `strict: true`.
- **Vite** as the build tool.
- **Pinia** for state.
- **Vue Router 4** with HTML5 history mode.
- **Axios** as the HTTP transport.
- **TanStack Query for Vue** (`@tanstack/vue-query`) for server-state caching of REST reads.
- **`vite-plugin-pwa`** for the installable shell + asset precache. Service worker uses a `NetworkFirst` strategy for `/api/*` GETs (so the user doesn't see stale data when online). No queued mutations.
- **Tailwind CSS** + a small set of headless component primitives (`@headlessui/vue` or equivalent) for accessible defaults.
- **Vitest** + **Vue Test Utils** for unit; **Playwright** for E2E (per project CI conventions).

### Layout: chat-first

```
┌──────────────────────────────────────────────────────────────┐
│ AppShell                                                     │
│  ┌─────────┬────────────────────────────┬──────────────────┐ │
│  │         │                            │                  │ │
│  │ Sidebar │       MainPane             │     ChatDock     │ │
│  │  (lists,│   (RouterView)             │   (always-on,    │ │
│  │   goals)│                            │    collapsible)  │ │
│  │         │                            │                  │ │
│  └─────────┴────────────────────────────┴──────────────────┘ │
└──────────────────────────────────────────────────────────────┘
```

- **`ChatDock` is always present** when authenticated. It is the primary capture surface and persists across route changes (it is *not* a route).
- The classic list/form UI lives in `MainPane` as routed views.
- On mobile (< 768px), the layout collapses: sidebar becomes a sheet, ChatDock becomes a bottom-anchored composer that expands to full-screen on focus.

### Component tree

Top-level only; presentational primitives (`Button`, `Badge`, `Input`) are implied.

```
App.vue
└─ AppShell.vue                            (auth gate, layout, theme)
   ├─ AppSidebar.vue                       (list nav, goal nav, settings link)
   │   ├─ SidebarListItem.vue
   │   ├─ SidebarGoalItem.vue
   │   └─ AddListInline.vue
   ├─ MainPane (RouterView)
   │   ├─ TodayView.vue                    (overdue + due today + agent suggestions)
   │   │   ├─ TodayHeader.vue              (one-tap prompts: "Plan my week", etc.)
   │   │   └─ TodoSection.vue (×3)
   │   ├─ TodoListView.vue                 (one list, filtered/sorted)
   │   │   ├─ FilterBar.vue
   │   │   ├─ TodoItem.vue                 (presentational)
   │   │   │   ├─ TodoCheckbox.vue
   │   │   │   ├─ PriorityBadge.vue
   │   │   │   ├─ DueDateChip.vue
   │   │   │   ├─ DeferralHint.vue         ("deferred 3 times" — Area C cue)
   │   │   │   └─ TodoItemMenu.vue
   │   │   └─ EmptyListState.vue
   │   ├─ GoalView.vue                     (one goal + its decomposed todos)
   │   │   ├─ GoalHeader.vue
   │   │   ├─ GoalDecomposeButton.vue      (triggers POST /goals/{id}/decompose)
   │   │   └─ TodoSection.vue
   │   ├─ WeeklyReviewWizard.vue           (multi-step: wins, overdue, intentions)
   │   ├─ NotificationPreferencesView.vue
   │   │   ├─ ChannelToggle.vue (×3: email, slack, sms)
   │   │   ├─ QuietHoursPicker.vue
   │   │   └─ TestDeliveryButton.vue
   │   └─ ProfileView.vue                  (display name, time zone, sign out)
   └─ ChatDock.vue                         (always-on)
       ├─ ConversationList.vue             (collapsed picker)
       ├─ MessageList.vue
       │   ├─ MessageBubble.vue            (role: user / assistant / tool)
       │   └─ ToolCallIndicator.vue        ("doing X…" affordance per ADR-001)
       └─ Composer.vue
           ├─ TextInput.vue
           └─ LanguageSelector.vue         (per Area A "any language"; agent I/O is multi-language; composer is text-only in the shipped app)
```

Auxiliary, not under AppShell:
- `LoginView.vue` (route: `/login`) — primary CTA to `/auth/login/Auth0` (Google enabled in Auth0 tenant).
- `OAuthErrorView.vue` (route: `/login/error`) — surfaces ProblemDetails from a failed callback.

### Container vs presentational split

- **Container components** (`*View.vue`, `ChatDock.vue`, `AppSidebar.vue`) own data fetching via `vue-query` and dispatch to stores.
- **Presentational components** (`TodoItem.vue`, `MessageBubble.vue`, `PriorityBadge.vue`) take props and emit events. No store imports, no API calls.
- Tests for presentational components are pure render tests; tests for containers mock the API client.

### Pinia stores

Each store is one file in `src/stores/`. Stores own UI state; **server state lives in vue-query caches**, not in stores. (Mixing the two is the most common Pinia footgun.)

| Store | Owns |
|-------|------|
| `useAuthStore` | `currentUser` (from `/api/v1/me`), `isLoading`, sign-out action |
| `useUIStore` | Theme, sidebar-open, chat-dock-open, active modal id, per-operation loading flags (keyed by operation name) |
| `useChatStore` | Active conversation id, in-flight SSE state, partial assistant response buffer, selected language |
| `useFiltersStore` | Active list filter, sort, search query (persisted to URL query params via the router) |
| `useNotificationPrefsStore` | Optimistic local copy of preferences during edit |

What is **not** a store: todos, lists, goals, conversations. Those are server entities; vue-query handles them.

### Vue Router

| Path | View | Guard |
|------|------|-------|
| `/login` | `LoginView` | Anonymous-only (redirect authed users to `/`) |
| `/login/error` | `OAuthErrorView` | Anonymous |
| `/` | redirect → `/today` | |
| `/today` | `TodayView` | RequireAuth |
| `/lists/:listId` | `TodoListView` | RequireAuth |
| `/lists/:listId/todos/:todoId` | `TodoListView` (+ detail panel) | RequireAuth |
| `/inbox` | `TodoListView` (special: `listId` is null) | RequireAuth |
| `/goals/:goalId` | `GoalView` | RequireAuth |
| `/review` | `WeeklyReviewWizard` | RequireAuth |
| `/settings/notifications` | `NotificationPreferencesView` | RequireAuth |
| `/settings/profile` | `ProfileView` | RequireAuth |
| `*` | `NotFoundView` | — |

Auth guard checks `useAuthStore.currentUser`; if null, attempts a `/api/v1/me` fetch; on 401 redirects to `/login?returnUrl=<encoded current path>`. Cookie auth means there is no token to attach client-side — the browser sends it automatically.

### Generated API client

- TypeScript-Axios client generated from the OpenAPI spec produced by ADR-007.
- Generated into `src/api/generated/` — **never edited by hand**. CI fails if the file is committed with manual changes (checksum check).
- Wrapped by a hand-written `apiClient.ts` that:
  - Sets `withCredentials: true` (cookie auth).
  - Injects an `X-Correlation-Id` header (UUIDv4 per browser tab session) on every request.
  - Injects an `X-Idempotency-Key` (UUIDv4) on every unsafe verb where the call site declares it.
  - Parses RFC 7807 ProblemDetails into a typed `ApiError` object on non-2xx.
  - Retries idempotent requests (GET, PUT, DELETE, plus POSTs with an idempotency key) up to 2 times on 502/503/504 with jitter.
  - Routes 401 responses to a single handler that calls `useAuthStore.signOut()` + redirect.

### SSE chat consumption

- Use the browser-native `EventSource` for `POST /api/v1/conversations/:id/messages`. Since `EventSource` is GET-only, the actual implementation uses a `fetch` + `ReadableStream` reader to handle the POST + streaming response (a thin wrapper in `src/api/sseClient.ts`).
- `useChatStore` exposes `sendMessage(conversationId, text)` which:
  1. Optimistically appends the user message to the local buffer.
  2. Opens the SSE stream.
  3. On `token` events, appends to the in-flight assistant message.
  4. On `tool_call` / `tool_result` events, updates the `ToolCallIndicator` state.
  5. On `done`, finalizes the assistant message and refreshes any vue-query caches the tools may have invalidated (todos, goals, today view).
  6. On `error` or stream abort, rolls back the optimistic user message and surfaces an `ApiError`.
- The stream is cancelled if the user navigates away or sends a new message before completion (saves LLM tokens — important for cost budget per ADR-001).

### Voice input

**Not shipped.** The current client uses typed text in the composer only. Browser `SpeechRecognition` and a dedicated mic control were removed; reintroducing them requires an ADR-001/ADR-008 amendment. The agent’s multi-language I/O is unchanged (user types in any language; model responds accordingly).

### Loading and error state

- **Per-operation, never global.** A spinner over the entire app for any in-flight call would block the user from continuing while a background mutation completes.
- vue-query exposes `isLoading` / `isFetching` per query; components surface it locally (skeleton on `TodoListView`, inline spinner on a button after click).
- Mutations surface errors via toast (transient) + form-field error (persistent, from `errors` dict in ProblemDetails).
- 401 → silent re-auth flow (above). 403 → "you don't have access to this" empty state. 404 → "this no longer exists" empty state. 5xx → toast + retry button.

### Optimistic UI

- For low-stakes mutations (mark complete, defer, edit title), update the cache immediately and roll back on error.
- For high-stakes mutations (delete a list, delete a todo), no optimism — show a confirmation, then await server response, then update cache.
- Without `RowVersion`/`If-Match` (ADR-005 defers concurrency), there is no server-side conflict detection. Acceptable for a single-user product where two browsers open is the only conflict scenario.

### Accessibility (minimums)

Targets: WCAG 2.1 AA, plus the pitch's explicit screen-reader and keyboard promises.

- Every interactive element reachable by keyboard; visible focus ring (no `outline: none` without a replacement).
- Touch targets ≥ 44×44 px (WCAG 2.5.5).
- All form controls have associated `<label>`; all icon-only buttons have `aria-label`.
- Live regions: chat assistant messages stream into `aria-live="polite"`; toasts use `role="status"`.
- Color is never the only signal (priority uses badge text, not just color; overdue uses an icon + label, not just red).
- Skip-to-content link in `AppShell`.
- Modal traps focus; `Esc` closes; restores focus to trigger.
- Dark mode supported; respects `prefers-color-scheme`.

### Responsive breakpoints

Tailwind defaults, used consistently:

| Breakpoint | Width | Layout |
|------------|-------|--------|
| Mobile | `< 768px` | Single column; sidebar in sheet; chat dock as bottom composer |
| Tablet | `768–1023px` | Two columns: collapsible sidebar + main; chat as bottom panel |
| Desktop | `≥ 1024px` | Three columns: persistent sidebar + main + chat dock |

### Internationalization

- v1 ships English UI. The agent’s text I/O is multi-language (Area A); the surrounding chrome is not.
- Use `vue-i18n` from day one with all UI strings keyed (no inline literals in templates) so adding locales later is mechanical.

## Rationale

- **Composition API + `<script setup>`.** Strictly better TypeScript inference than Options API; less ceremony than `defineComponent({...})`.
- **vue-query for server state, Pinia for UI state.** Mixing them in stores leads to stale-state bugs and hand-rolled cache invalidation. vue-query handles refetch-on-window-focus, retry, deduplication, and stale-while-revalidate; Pinia is left to do what it's good at (UI state).
- **Generated API client over hand-written.** The OpenAPI spec is the contract (per ADR-007). Hand-written clients drift; generated ones don't.
- **Cookie auth + `withCredentials`.** No token plumbing, no localStorage XSS exposure, automatic CSRF defense via SameSite. ADR-006's choice cascades cleanly here.
- **Chat dock always-on, not a route.** The chat is the primary surface; making it a route would mean the user loses it when looking at a list. Persistent docking makes capture truly one tap from anywhere.
- **No service-worker mutation queue.** The pitch excludes offline editing. Building Background Sync infrastructure would tempt features the product hasn't asked for.
- **Per-operation loading state.** A global spinner is a lazy choice that makes the UI unusable while anything is happening. Per-operation state is more code but produces a noticeably better product.

## Consequences

### Positive

- The chat-first layout matches the pitch's primary value proposition; the classic UI is genuinely a fallback, not a competing surface.
- vue-query gives stale-while-revalidate "for free," so the UI feels fast even on slow networks.
- Generated client + ProblemDetails parsing means an `ApiError` thrown anywhere has the same typed shape — error handling is one function, not per-call code.
- Accessibility minimums are baked in from the first component, not retrofitted.

### Negative

- The persistent ChatDock takes screen real estate that some users will want collapsed. Solution: a collapse affordance + remembered preference in `useUIStore`.
- vue-query has a learning curve for developers who haven't used it. Mitigation: a short cookbook entry covering the three patterns we use (query, mutation with optimistic update, dependent query).
- SSE handling via `fetch` + `ReadableStream` is more code than `EventSource` would have been. Unavoidable because the chat send is a POST.

## Alternatives Considered

- **React + Next.js.** Rejected — pitch implicitly chose Vue (per the existing brief and the React-vs-Vue file structure already present in `src/frontend/`); switching would be a re-platform without product benefit.
- **Options API.** Rejected — weaker TypeScript ergonomics; less idiomatic in Vue 3.
- **Vuex.** Rejected — Pinia is the official replacement, simpler, with better TS types.
- **Hand-written API client.** Rejected — drift from spec is inevitable.
- **Global loading spinner / global error banner.** Rejected — degrades UX; per-operation is the right granularity.
- **Service-worker mutation queue (Workbox Background Sync).** Rejected — pitch excludes offline editing; building it would invite scope creep.
- **Putting server entities in Pinia.** Rejected — leads to manual cache management and stale data; vue-query exists to solve this.
- **Chat as a route, not a dock.** Rejected — undermines the "primary capture surface" promise.

## Compliance & Review

This ADR owns:

- Component tree shape and the container/presentational split
- Pinia store boundaries and the rule that *server state lives in vue-query, not stores*
- Vue Router routes and the auth guard
- Generated API client + Axios interceptor responsibilities
- SSE chat consumption pattern
- Whether voice/mic input is in scope (currently **out**; document changes if reintroduced)
- Per-operation loading and error surfacing
- Optimistic-UI policy (low-stakes only)
- Accessibility minimums and responsive breakpoints
- i18n plumbing (keyed strings from day one)

A PR may not, without amending this ADR:

- Hand-edit `src/api/generated/`.
- Put server entities (todos, lists, goals, conversations) into a Pinia store.
- Introduce a global loading spinner or app-wide error banner.
- Suppress focus rings without replacement.
- Use color as the only signal for status.
- Add a Background Sync registration or any offline mutation queue.
- Add a UI string in a template without an i18n key.

A PR adding a new view must:

1. Provide both keyboard and screen-reader walkthroughs (manual test note in PR description).
2. Pass an axe-core accessibility check in Playwright.
3. Use vue-query for any server reads.
4. Surface 401 / 403 / 404 / 5xx via the standard handlers.
