# Feature Specification

> Anchored to [`docs/pitch.md`](../../docs/pitch.md). The pitch is the source of truth for *what* we are building. This spec restates the pitch as a structured, testable feature list and is the canonical input to every ADR in `Design/`.

---

## Vision

A personal task manager you **talk with**, not one you operate. Capture what's in your head in plain language — typed in any language you work in (spoken capture deferred) — get proactive help surfacing what matters, and trust the system to reach you on whatever channel you actually check.

The agent is the primary surface. The classic list/form UI is a deliberate fallback for when clicking is faster than talking, not a parallel product.

---

## Personas

**Priya — overloaded professional.**
Captures tasks during a commute or between meetings, often by voice. Wants the system to remember details so she doesn't have to. Switches between English and Hindi mid-sentence. Reads notifications on Slack during the workday and email at night.

**Marcus — goal-oriented planner.**
Sets quarterly goals ("ship the v2 launch") and wants the agent to break them into real, scheduled tasks he can act on. Reviews progress weekly. Prefers SMS reminders for time-critical items because he silences other notifications.

---

## Feature Areas

Each line is tagged `[MVP]` (in v1) or `[Later]` (after v1). MVP/Later derive directly from the pitch; nothing here adds scope beyond it.

### A. Conversational capture & operation

- Natural-language chat with the agent to add, change, complete tasks `[MVP]`
- Voice capture in any language the user works in `[Later]` — not shipped in the current web client (text-only input); may return via browser speech APIs in a follow-up
- Classic list/form UI as a fallback for click-faster-than-talk moments `[MVP]`

### B. Clarity & insight

- One-tap prompts ("What's due today?", "Plan my week") to start the day `[MVP]`
- Goal decomposition — agent breaks a stated goal into actionable tasks `[MVP]`
- Visual cues for overdue, done, and active work `[MVP]`

### C. Proactive assistance

- Nudges when tasks pile up, go stale, or get repeatedly deferred `[MVP]`
- Structured weekly review (celebrate wins, clear overdue, set intentions) `[MVP]`
- Prioritization hints with explanation ("you've deferred this three times") `[MVP]`

### D. Multi-channel reach

- Reminders via email, Slack DM, and SMS — user picks which channel and when `[MVP]`
- Notification preferences screen so the user controls signal-to-noise `[MVP]`

### E. Auth & privacy

- Sign in with Google via Auth0 (no Violet password) `[MVP]`
- Per-user data isolation — your tasks are yours; no one else can see them, ever `[MVP]`

### F. Surfaces & accessibility

- Can be added to a phone's home screen and opened like a normal app — no App Store or Play Store download required (this is called a "Progressive Web App", or PWA) `[MVP]`
- Keyboard-friendly on desktop `[MVP]`
- Accessible to screen readers (WCAG 2.1 AA) `[MVP]`

---

## Explicitly NOT in v1

Verbatim from the pitch's "What's explicitly *not* in v1" section. These are not regressions — they are deliberate scope decisions:

- Sharing & collaboration
- Recurring tasks
- Subtasks
- Attachments
- Offline editing
- Audit history
- Import/export
- Push notifications
- Email/password sign-up

Any ADR that proposes implementing one of these without an updated pitch is out of scope.

---

## Future / Deferred

Captured here so we don't rediscover them later. These are *not* committed work — they live here as the running list of "next-conversation candidates":

- **From the pitch's exclusion list** (above): sharing, recurring tasks, subtasks, attachments, offline editing, audit history, import/export, push notifications, email/password sign-up.
- **Technical concerns we are choosing not to build now:**
  - Soft-delete with undo (depends on audit history scope)
  - Background Sync / offline mutation queue
  - RowVersion / optimistic concurrency (`If-Match` / `ETag` enforcement)
  - Activity log / audit trail
  - Multi-device live sync (real-time collaboration)
  - Agent retrieval over long-tail user history (RAG)
  - Dedicated iOS and Android apps downloaded from the App Store / Play Store (only if the home-screen web version isn't enough)
  - Multi-tenant SaaS with team accounts

When any of these is reconsidered, the pitch must be updated first; the corresponding ADR follows.

---

## Success Criteria

Measurable outcomes used to judge whether v1 has shipped:

1. **End-to-end first-run.** A new user can sign in with Google (through Auth0), capture a task by voice, and receive a Slack reminder, in under 60 seconds wall clock.
2. **Capture accuracy.** ≥ 95% of natural-language captures create the right task without user correction (measured against a golden set).
3. **Chat feels fast.** For a typical message, the agent starts replying within **1 second** and finishes its full answer within **5 seconds** — on at least 95 out of every 100 messages. (The "95 out of 100" rule means we ignore the occasional slow one and hold ourselves to the common case.)
4. **Feels like a real mobile app.** A user can add the site to their phone's home screen and it opens like a normal app — no App Store or Play Store needed. It must score **90 or higher** on Google's free "Lighthouse" quality check, which grades how installable, accessible, and fast the mobile experience is.
5. **Privacy invariant.** Zero cross-user data leaks across the test suite — every user-scoped query proves it filters by owner.
