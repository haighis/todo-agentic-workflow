# Chat

_Started 2026-04-19 01:16 UTC_

---

## User

# Product Pitch

**A personal task manager that *talks with you* — not one you have to operate.** Capture what's in your head in plain language, get proactive help surfacing what matters, and trust it to reach you on whatever channel you actually check.

---

## What we're building

### Capture effortlessly — so nothing slips

- Chat with the agent in natural language to add, change, and complete tasks
- Speak to your tasks — hands-free capture by voice, in any language you work in
- Fall back to a classic list/form UI when you'd rather just click

### Get clarity — so you always know what's next

- One-tap prompts ("What's due today?", "Plan my week") to start the day
- Goal decomposition — tell the agent "launch the product next month" and it breaks the work into real tasks
- Clear visual cues for what's overdue, what's done, and what's still on your plate

### Stay on top — so the system remembers, not you

- Proactive nudges when things pile up, go stale, or keep getting deferred
- A structured weekly review to celebrate wins, clear overdue, and set intentions
- Prioritization hints that explain *why* ("you've deferred this three times")

### Reach you where you already are

- Task reminders via email, Slack DM, or SMS — you pick which and when
- A preferences screen so you control the signal-to-noise

### Works for everyone, privately

- Sign in with Google via Auth0 — no new password to remember on Violet
- Your tasks are yours; no one else can see them, ever
- Installs on your phone like a native app; keyboard-friendly on desktop; accessible to screen readers

---

## What's explicitly *not* in v1 (and that's OK)

Sharing & collaboration · Recurring tasks · Subtasks · Attachments · Offline editing · Audit history · Import/export · Push notifications · Email/password sign-up

## Assistant

I'll design a personal task manager using the Violet Design System. Before I start, I have questions to make sure I build the right thing.

_[tool: list_files]_

_[tool: questions_v2]_

## User

Questions answered:
- deliverable: Both mobile + desktop, as one connected prototype
- hero_surface: Chat with the agent (primary capture), Goal decomposition flow, Today / home view (what's next), Weekly review, Voice capture (hands-free), Classic list / form fallback
- chat_primary: Chat IS the home — list view is secondary, accessed from chat
- chat_treatment: 1
- agent_personality: Thoughtful journaler — reflective, asks questions back
- variations: 3 distinct directions — safe, bolder, most novel
- boldness: Editorial — lean into Fraunces, generous whitespace, magazine-like
- tweaks_wanted: Empty vs full state (lots of tasks vs fresh start), Accent color (violet / clay / moss / wheat), Agent personality (librarian / collaborator / chief-of-staff), Chat bubble style
- voice_depth: Full modal + show the agent parsing into a structured task
- nudge_style: A dedicated 'for you' section with 1–3 nudge cards

## Assistant

I have what I need. Let me explore the design system assets, then build.

_[tool: read_file]_

_[tool: read_file]_

_[tool: list_files]_

Wait — there's already a "Violet Todo.html" open in the user's pane. Let me check what exists.

_[tool: list_files]_

Empty project — they're looking at a placeholder. Let me set up and build.

_[tool: update_todos]_

_[tool: copy_files]_

_[tool: copy_starter_component]_

_[tool: copy_starter_component]_

_[tool: snip]_

Now let me plan the architecture and start building. I'll split into logical files:

- `index.html` / `Violet Todo.html` — shell with Tweaks, stage, both frames
- `styles/app.css` — app-specific styles on top of tokens
- `components/data.jsx` — shared state, tasks, agent responses
- `components/icons.jsx` — small icon set (avoid lucide dependency complexity)
- `components/chat.jsx` — chat UI (the primary home)
- `components/mobile.jsx` — mobile app (inside iOS frame)
- `components/desktop.jsx` — desktop app (inside browser frame)
- `components/tweaks.jsx` — tweaks panel

Let me start.

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

Now the shared data/state module.

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

_[tool: snip]_

_[tool: write_file]_

_[tool: snip]_

_[tool: show_html]_

_[tool: show_html]_

<notice>Context pressure — snipping early phases that are resolved.</notice>

_[tool: get_webview_logs]_

_[tool: snip]_

Clean render. Let me screenshot to verify quickly.

_[tool: save_screenshot]_

Let me finish — call `done` to deliver.

_[tool: done]_

_[tool: snip]_

_[tool: fork_verifier_agent]_

Violet — a chat-first task manager built on the Violet Design System.

**What's on the page:**
- **Direction 01 (safe·editorial)** — mobile (iOS frame) + desktop (browser window), both chat-first. Tab between Chat / Today / Review / Reach.
- **Voice capture** — three moments shown static; tap the mic in either frame to see it live (listening → transcript → parsed task).
- **Direction 02 (bolder)** — deep-violet full-bleed morning brief + goal decomposition view.
- **Direction 03 (novel)** — "the page": no bubbles; Violet writes in the margin while you write in the body. A journal that talks back.
- **Supporting states** — notification preferences, Google via Auth0 sign-in.

**Tweaks** (toolbar toggle): accent (violet/clay/moss/wheat), agent personality (journaler/collaborator/librarian — rewrites copy), bubble style (editorial/card/minimal), and full-vs-empty state.

**Caveats:** Sample conversation is scripted; no real LLM. The "page" direction is desktop-only for now. Agent copy is my draft — send real sample lines and I'll recalibrate.

