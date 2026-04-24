# ADR-002: Notifications & Scheduling

**Status:** Accepted
**Date:** 2026-04-18

## Context

[`features.md`](features.md) Areas C and D commit us to:

- **Proactive nudges** when tasks pile up, go stale, or get repeatedly deferred (Area C).
- **Structured weekly review** (Area C) — a recurring per-user job.
- **Reminders via email, Slack DM, and SMS** with the user choosing channel and timing (Area D).
- **Notification preferences screen** so the user controls signal-to-noise (Area D).

The pitch is explicit on what is **out**: no push notifications (web push or native), no recurring tasks. Everything outbound in v1 is on a server-decided schedule, delivered through user-chosen channels.

This ADR owns:

- Outbound delivery to email / Slack DM / SMS.
- Background job scheduling for reminders, nudges, weekly review, and conversation pruning.
- User preference shape and dispatch logic (channel selection, quiet hours, frequency caps, opt-out compliance).

It builds on:

- [ADR-005](adr-005-data-model.md) — `NotificationPreference` (with `ChannelBinding` children) and `ScheduledJob` aggregates.
- [ADR-006](adr-006-authentication-and-multi-tenancy.md) — every job acts on behalf of a User; impersonation pattern is defined there.
- [ADR-007](adr-007-backend-api.md) — preference endpoints (`GET/PUT /api/v1/notification-preferences`, test-delivery endpoint).
- [ADR-001](adr-001-conversational-agent.md) — the `set_reminder` tool calls into this subsystem; the prioritization model produces nudge reasons; the weekly review precomputes a conversation.

It does **not** own:

- Web push or native push (excluded).
- The notification preferences UI (ADR-008).
- The agent's reasoning about *when* to nudge (ADR-001 owns the model and prompt; this ADR owns the *delivery* of whatever the model produces).

## Decision

### Channels

| Channel | Provider | Identifier on user side |
|---------|----------|-------------------------|
| Email | **SendGrid** | `Email` from User profile (overridable per-channel in preferences) |
| Slack DM | **Slack Web API** (`chat.postMessage`) | `slackUserId` obtained via per-user OAuth grant for `chat:write` and `users.profile:read` |
| SMS | **Twilio** | `phoneNumber` (E.164) supplied by the user in preferences (verified by sending a one-time code) |

Provider choice is configurable via DI but a single implementation per channel ships in v1. Switching providers is a focused PR, not a runtime toggle.

### Channel abstraction

```csharp
public interface INotificationChannel
{
    Channel Kind { get; }                                    // Email / Slack / Sms
    Task<DeliveryResult> SendAsync(
        OutboundNotification message,
        ChannelBinding binding,
        CancellationToken ct);
}
```

- `OutboundNotification` carries: subject (channel-appropriate), short body (≤ 160 chars for SMS), long body (rendered for email/Slack), an action URL (deep-link into the SPA), and an idempotency key.
- One implementation per channel; registered with `AddKeyedScoped<INotificationChannel>(channel)`.
- The dispatcher (below) resolves the right implementation by `Channel` enum.

### Preferences shape (recap from ADR-005)

`NotificationPreference` (one per User), with one `ChannelBinding` per channel:

- `IsEnabled` — channel on/off.
- `Address` — channel-specific (email/phone/slackUserId).
- `QuietHoursStartLocal`, `QuietHoursEndLocal` — `TimeOnly` in the user's `IanaTimeZone`. Quiet hours block delivery; deferred to the next allowed window.
- `DailyCap` — max sends per channel per day (default: email 5, Slack 10, SMS 3). Exceeded → that send is skipped (logged, not queued).
- Per-channel **per-event opt-out** (e.g. "no SMS for stale-task nudges, just email") via a small `EventOptOut` table keyed by `(BindingId, JobType)`.

Compliance footers added by the channel implementation:

- **Email:** `List-Unsubscribe` header + visible footer link to a one-click unsubscribe (signed token, expires in 30 days). Unsubscribing turns off the email channel.
- **SMS:** appends `Reply STOP to opt out` on the first message of the day; Twilio's STOP handling is wired to a webhook that disables SMS.
- **Slack:** the user can revoke the OAuth grant in Slack; we treat 403s as "channel disabled" and turn it off.

### Scheduler

**Hangfire**, hosted in-process by the API.

- Storage: shared with the application database (SQLite for MVP, PostgreSQL when promoted).
- Dashboard: enabled at `/hangfire`, behind `RequireSystem` (not exposed publicly).
- Worker count: 4 (configurable). One BackgroundService.
- Job-store retention: 7 days for succeeded jobs, 30 days for failed (then pruned by Hangfire's own GC).

### Job catalogue

Every job mirrors a row into the `ScheduledJob` aggregate (per ADR-005) at creation, updates `Status = Running` on enter, and `Status = Succeeded | Failed` on exit. The user sees those rows via `GET /api/v1/scheduled-jobs`.

| Job | Trigger | Action |
|-----|---------|--------|
| `SendReminderJob` | One-off, scheduled by `set_reminder` tool (ADR-001) or by user via UI | Sends a single notification for one TodoItem at one moment |
| `WeeklyReviewJob` | Recurring, per user, on user-chosen day/time | Pre-computes the weekly review payload (see ADR-001), creates a `Conversation` of `Type = WeeklyReview`, sends a notification with a deep-link to `/review` |
| `StaleTaskNudgeJob` | Recurring daily, per user | Finds incomplete todos older than N days with no recent activity; runs Haiku scoring (ADR-001) to generate a reason; sends one summary notification (not one per task) |
| `DeferredTaskNudgeJob` | Triggered when a task crosses `DeferralCount >= 3` | Sends a single notification with the agent's prioritization hint |
| `PruneConversationsJob` | Recurring daily, system-wide | Deletes `Message` rows older than 90 days (ADR-001 retention) |
| `RetryFailedDeliveriesJob` | Recurring every 5 minutes, system-wide | Picks up `ScheduledJob` rows in `Failed` with retries remaining |

Recurring jobs are registered via `RecurringJob.AddOrUpdate` at startup, keyed by job id (so re-deploys don't duplicate them).

### Dispatch flow

```
[Trigger]
   │
   ▼
Create ScheduledJob row (Status = Pending)
   │
   ▼
Enqueue Hangfire job
   │
   ▼
Worker picks up job
   │
   ├─► Update ScheduledJob.Status = Running
   │
   ├─► Resolve User preferences
   │
   ├─► For each enabled channel applicable to this job type:
   │     ├─ Quiet-hours check ──► defer to next allowed window
   │     ├─ Daily-cap check ──► skip (logged)
   │     ├─ Per-event opt-out check ──► skip
   │     ├─ Render OutboundNotification (channel-appropriate body)
   │     └─ INotificationChannel.SendAsync(...)
   │           ├─ on success ──► record delivery
   │           └─ on failure ──► classify (transient vs permanent)
   │                              ├─ transient: enqueue retry with backoff
   │                              └─ permanent: dead-letter, surface metric
   │
   └─► Update ScheduledJob.Status = Succeeded | Failed
```

### Idempotency

- Every send carries an idempotency key: `sha256(jobType:userId:relatedEntityId:scheduledForUtc)`.
- The channel implementation passes the key to the provider where supported (Twilio `IdempotencyKey`, SendGrid `X-Message-Id`); otherwise stores `(IdempotencyKey, ProviderMessageId)` in a local `DeliveredNotification` table to detect Hangfire retry replays.
- Replays return the original delivery without sending again.

### Failure handling and retries

- **Transient failures** (5xx, 429, network timeout): exponential backoff with jitter — 1m, 5m, 30m, 2h, 6h. Max 5 attempts. Hangfire's built-in retry filter is configured, not custom.
- **Permanent failures** (4xx other than 429, invalid recipient, revoked Slack grant): no retry; the binding for that channel is **disabled** automatically and a system event is logged for the user to see in preferences ("SMS disabled — Twilio rejected the number").
- **Dead-lettered** jobs are visible in the Hangfire dashboard and counted by a Prometheus metric (`notification_dead_letter_total{job,channel}`). An alert fires above a low threshold.

### Quiet hours, frequency caps, opt-out

- Quiet hours are evaluated **at send time**, in the user's `IanaTimeZone`. If inside quiet hours, the job is **rescheduled** to the next allowed minute on the same channel; not silently dropped.
- Daily cap is **per channel per UTC day** (kept simple for v1; per-user-local-day adds boundary edge cases not worth the complexity).
- Per-event opt-out (`EventOptOut`) is evaluated per `(BindingId, JobType)`. An event silently skipped by opt-out still records a `ScheduledJob` row (`Status = SkippedByPreference`) so the user has visibility into why nothing arrived.

### Test delivery

`POST /api/v1/notification-preferences/channels/{channel}/test` (ADR-007):

- Sends a one-line message ("Test from your task manager — your channel is working") through the chosen channel's provider, using the binding's current configuration.
- Bypasses quiet hours and daily caps (this is a user-initiated test).
- Returns 202 and the resulting `ScheduledJob.Id` so the frontend can poll status.

### Observability

Prometheus metrics:

- `notification_send_total{job, channel, status="sent|failed|skipped_quiet|skipped_cap|skipped_optout"}`
- `notification_send_duration_seconds{channel}`
- `notification_dead_letter_total{job, channel}`
- `notification_provider_error_total{channel, code}`
- `hangfire_jobs_in_state{state}` (succeeded, processing, scheduled, failed)

Logs (structured, with `userId`, `jobId`, `channel`, `idempotencyKey` fields).

### Security

- Provider credentials in environment variables / Kubernetes secrets (per ADR-006 secrets handling).
- Slack OAuth grant: minimum scopes (`chat:write`, `users.profile:read`); no workspace-wide scopes.
- Twilio webhook for STOP keyword: signature-verified using the configured auth token; unverified requests rejected.
- SendGrid one-click unsubscribe: signed token, 30-day expiry.
- Phone number verification: 6-digit code, expires in 10 minutes, max 5 attempts before the binding is locked for 24 hours.

## Rationale

- **Hangfire over a custom worker.** Hangfire is mature, ships a dashboard, has the retry semantics we need, and uses the same SQL store as the app — no new operational dependency. Quartz.NET is the obvious alternative; Hangfire wins on dashboard ergonomics and the per-user job introspection we need for `GET /api/v1/scheduled-jobs`.
- **One concrete provider per channel in v1.** Defining `INotificationChannel` is enough abstraction to test with fakes; supporting two SMS providers simultaneously would be premature.
- **Quiet hours as deferral, not drop.** Users will be confused if a "nudge" disappears because they were asleep; rescheduling preserves intent.
- **Daily caps in UTC.** Local-day boundaries seem more user-friendly but introduce DST edge cases (jobs sent twice or zero times across a transition). The cap is meant to be a coarse rate limit, not a precise quota; UTC is correct.
- **Per-channel disable on permanent failure.** A bounced email or revoked Slack grant is the user's problem to fix in preferences; quietly retrying forever wastes provider quota and may hurt sender reputation.
- **Idempotency key derived deterministically.** Hangfire retries are at-least-once; a deterministic key lets the channel layer dedupe without needing a separate "have I sent this" record per send.

## Consequences

### Positive

- Pitch's "reach you where you already are" is implemented end-to-end with concrete providers, real preference shapes, and real opt-out compliance.
- The user can see exactly what's queued and why something didn't arrive (`ScheduledJob` rows with explicit skip reasons) — no silent failures.
- Adding a fourth channel later (e.g. Discord) is a single `INotificationChannel` implementation + an enum value + an `EventOptOut` migration.
- Compliance footers are baked in, not retrofitted.

### Negative

- Three providers (SendGrid, Slack, Twilio) means three vendor accounts, three sets of credentials, and three monitoring dashboards. Operational surface area is real.
- Hangfire dashboard at `/hangfire` requires careful auth; misconfiguration would expose internal job state. Mitigation: dashboard authorization filter checks `RequireSystem`, validated by an integration test.
- Twilio SMS is the most expensive channel; a runaway loop could rack up cost. Daily caps + per-channel rate limits cap the blast radius, but careful job design (e.g. one summary message instead of one per task) is mandatory.
- SQLite + Hangfire is fine for single-instance MVP; multi-instance requires PostgreSQL/SQL Server (Hangfire's SQLite storage is community, not first-party). Tracked alongside the broader PostgreSQL migration.

## Alternatives Considered

- **Quartz.NET** instead of Hangfire. Rejected — same job model, less batteries-included; we'd build a dashboard ourselves.
- **Cron + a custom worker.** Rejected — reinventing job persistence, retries, and visibility.
- **Managed background jobs** (Azure WebJobs, AWS Step Functions). Rejected — couples the architecture to a cloud, with no v1 benefit over in-process Hangfire.
- **Resend / Postmark** instead of SendGrid for email. Both viable; SendGrid chosen for free tier + breadth. Switchable behind `INotificationChannel`.
- **MessageBird / Vonage** instead of Twilio for SMS. Both viable; Twilio chosen for documentation and developer ergonomics.
- **Web Push** for in-browser delivery. Rejected — pitch explicitly excludes push notifications.
- **In-app notification inbox.** Out of scope for v1 — the app is open and chat is always-on; there is nowhere for an "inbox" to sit that isn't redundant with the chat dock. Reconsidered if user research shows demand.
- **One global "send" rate limit instead of per-channel daily caps.** Rejected — per-channel caps map directly to the user's mental model (and to Twilio cost).

## Compliance & Review

This ADR owns:

- Channel choices (SendGrid / Slack / Twilio) and the `INotificationChannel` abstraction
- Background job runtime (Hangfire) and the job catalogue
- Dispatch flow including quiet hours, daily caps, per-event opt-out
- Idempotency key derivation
- Retry policy and dead-letter handling
- Compliance posture (unsubscribe, STOP, OAuth grant revocation)
- Test-delivery endpoint behavior
- Observability metrics for delivery
- Provider credential handling

A PR may not, without amending this ADR:

- Add a fourth notification channel.
- Replace Hangfire as the job runner.
- Skip the `ScheduledJob` mirror row for a job that touches user data.
- Send notifications outside the `INotificationChannel` interface.
- Disable compliance footers (unsubscribe / STOP).
- Expose the Hangfire dashboard without `RequireSystem`.
- Implement web push or in-app inbox.

A PR adding a new job type must:

1. Add a value to the `JobType` enum (ADR-005).
2. Register a recurring or trigger pathway and update the catalogue table here.
3. Honor quiet hours, daily caps, and per-event opt-out by going through the dispatcher (no direct `SendAsync` calls outside it).
4. Add a Prometheus metric label for the new job type.
5. Include a test that asserts the job appears as a `ScheduledJob` row visible to the owning user via `GET /api/v1/scheduled-jobs`.
