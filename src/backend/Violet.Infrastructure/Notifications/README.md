# Violet.Infrastructure.Notifications

Sprint 4 implementation of the outbound-notification surface (plan-002 Phases 1–3).

## Layout

| Layer            | Type                                | Role                                                                       |
|------------------|-------------------------------------|----------------------------------------------------------------------------|
| Application      | `IChannelDispatcher`                | Per-channel send abstraction (one method, one return type).                |
| Application      | `INotificationChannelRegistry`      | Routes a `Channel` enum to the right dispatcher; falls back to no-op.      |
| Application      | `INotificationTemplateRenderer`     | `templateId + data` → `subject + body + plaintextBody`.                    |
| Application      | `IDailyDispatchCap`                 | Tracks per-user/per-channel sends inside a UTC day.                        |
| Application      | `DispatchNotificationCommand`       | MediatR command — preference lookup, quiet hours, cap, retry, audit.       |
| Application      | `NotificationRetryPolicy`           | 3 retries with backoffs 200ms / 1s / 5s, honours provider Retry-After.     |
| Application      | `INotificationScheduler`            | `Schedule(at)` / `Cancel(id)`; persists `ScheduledJob` + Hangfire entry.   |
| Application      | `IAgentSidecarClient`               | HTTP wrapper for recurring jobs to call into the agent sidecar.            |
| Infrastructure   | `SendGridDispatcher`                | Email via the `SendGrid` SDK with Dynamic Templates.                       |
| Infrastructure   | `SlackDispatcher`                   | `chat.postMessage` via raw `HttpClient`; per-user OAuth bot token.         |
| Infrastructure   | `TwilioDispatcher`                  | Twilio REST API via `HttpClient` + Basic auth; SDK still available.        |
| Infrastructure   | `NoOpDispatcher`                    | Fallback for `Channel.None` / unknown bindings; logs at Warning.           |
| Infrastructure   | `NotificationChannelRegistry`       | Walks every registered `IChannelDispatcher` and indexes by channel.        |
| Infrastructure   | `InMemoryDailyDispatchCap`          | Single-pod cap counter — `TODO: redis-backed for multi-pod`.               |
| Infrastructure   | `HangfireNotificationScheduler`     | `INotificationScheduler` impl backed by Hangfire's `IBackgroundJobClient`. |
| Infrastructure   | `NotificationJob`                   | Hangfire job entry point — loads row, dispatches, updates status.          |
| Infrastructure   | `NotificationRecurringJobs`         | DailyNudge / WeeklyReview / Prune cron registrations + entry methods.      |
| Infrastructure   | `AgentSidecarClient`                | `IAgentSidecarClient` impl — `Bearer` + `X-Acting-User-Id` per call.       |

## Wiring

`Program.cs` calls `services.AddVioletNotifications(builder.Configuration, builder.Environment)`. That extension:

- Binds `Notifications:SendGrid`, `Notifications:Slack`, `Notifications:Twilio`, `Notifications:AgentSidecar` with `ValidateDataAnnotations + ValidateOnStart` outside Development/Test.
- Registers named HttpClients (`violet-slack`, `violet-twilio`, `violet-agent-sidecar`).
- Registers each `IChannelDispatcher` as scoped + the singleton `NotificationChannelRegistry`.
- Registers `BuiltInNotificationTemplateRenderer`, `InMemoryDailyDispatchCap`, `HangfireNotificationScheduler`, `NotificationJob`, `NotificationRecurringJobs`.

After the app is built, `NotificationRecurringJobs.RegisterAll(IRecurringJobManager)` installs the three cron jobs (skipped in the Test environment).

## Template rendering

`BuiltInNotificationTemplateRenderer` ships these template ids:

- `reminder_task_due`
- `reminder_task_overdue`
- `weekly_review_ready`
- `nudge_task_deferred`
- `test_delivery`

Substitution is `{{key}}` → `data["key"]`. SendGrid Dynamic Templates resolve server-side when the `Notifications:SendGrid:TemplateIds[id]` map carries an entry — the dispatcher hands them the data dictionary and the rendered subject/body slots are ignored.

## Retry policy

`NotificationRetryPolicy.ExecuteAsync` runs the dispatcher up to four times total (initial + three retries):

1. Provider returns success → return immediately.
2. Provider returns a permanent failure (4xx that isn't 429) → return immediately.
3. Provider returns a transient failure (5xx, 429, network) → wait `RetryAfterSeconds` (provider hint) or the `Backoffs` schedule (200 ms / 1 s / 5 s) and retry.
4. After three retries, return the last result. The dispatcher records a `FailedDispatch` audit row.

The retry counter increments `notifications_retries_total{channel,reason}`; final outcomes increment `notifications_dispatched_total{channel,outcome}` and observe `notification_dispatch_duration_seconds{channel,outcome}`.

## Idempotency

Every send carries an `X-Idempotency-Key` (Slack), `Idempotency-Key` (Twilio), or `X-Message-Id` (SendGrid) header derived from `sha256(userId|channel|templateId|sortedData|scheduledAt)`. Hangfire retries of the same job produce the same key, so providers de-duplicate at their side.

## Hangfire job contract

`NotificationJob.RunAsync(Guid scheduledJobId)` is the only entry point Hangfire is asked to invoke for a notification. Implementation contract:

1. Load the `ScheduledJob` row (bypassing the global query filter — the call is in `IgnoreQueryFiltersWhitelist`).
2. Skip if the row is already in a terminal state (`Cancelled` / `Succeeded` / `Failed`).
3. Push the row's `OwnerId` onto `IUserImpersonationScope` so the dispatcher pipeline runs in the user's context (preferences, caps, audit writes all stamp correctly).
4. Transition `Pending` → `Running` (idempotent — failure means another worker raced us; bail).
5. Send the `DispatchNotificationCommand` and transition to `Succeeded` / `Failed` based on the outcome.

Recurring jobs (`DailyNudgeScorer`, `WeeklyReviewComposer`, `PruneConversations`) follow a thinner contract — they do their own per-user fan-out via `IAgentSidecarClient` or directly via the database.

## Adding a new provider

1. Add a new value to `Channel` (Domain).
2. Implement `IChannelDispatcher` for that value (Infrastructure).
3. Add a strongly-typed options class to `Violet.Application.Notifications` and bind it in `AddVioletNotifications`.
4. Register the new dispatcher with `services.AddScoped<IChannelDispatcher, MyDispatcher>()` — the registry picks it up automatically.
5. Drop in unit + integration tests under `Violet.Infrastructure.Tests/Notifications/`.

## Deferred to later sprints

- **Webhook endpoints** (Slack / Twilio inbound) — plan-002 Phase 4. Helpers `SlackDispatcher.VerifyWebhookSignature` and `TwilioDispatcher.VerifyWebhookSignature` already ship.
- **Per-user-tz quiet hours / weekly-review schedule** — Sprint 4 evaluates UTC; Phase 4 swaps in NodaTime per `NotificationPreference.IanaTimeZone`.
- **Multi-pod daily cap** — replace `InMemoryDailyDispatchCap` with a Redis (or DB) backed implementation.
- **Slack `ChannelBinding.ProviderToken`** — the bot token currently rides in `ChannelBinding.Address` as `"&lt;token&gt;|&lt;channelId&gt;"`. Phase 4 splits it onto a dedicated encrypted column.
