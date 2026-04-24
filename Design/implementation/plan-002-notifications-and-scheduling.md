# Implementation Plan — ADR-002: Notifications & Scheduling

**ADR:** [adr-002-notifications-and-scheduling.md](../adr-002-notifications-and-scheduling.md)
**Depends on plans for:** ADR-003, ADR-005, ADR-006, ADR-007
**Feeds into plans for:** ADR-001, ADR-008

## Scope recap

Deliver the outbound-reach surface end-to-end: an `INotificationChannel` abstraction with one concrete implementation each for SendGrid (email), Slack Web API (DM), and Twilio (SMS); a Hangfire-hosted scheduler running the job catalogue (reminders, weekly review, stale-task nudge, deferred-task nudge, conversation pruning, retry); the dispatcher that resolves user preferences, enforces quiet hours / daily caps / per-event opt-outs, and mirrors every send into a `ScheduledJob` row; idempotency, retry, and dead-lettering semantics; a signed-token unsubscribe flow, a Twilio STOP webhook, a Slack-grant-revocation handler, and phone-number verification; the test-delivery endpoint; and Prometheus metrics with structured logs for every skip / send / failure.

## Deliverables

- `Violet.Notifications` class library: channel abstraction, dispatcher, job definitions, preference evaluator.
- `Violet.Notifications.SendGrid`, `Violet.Notifications.Slack`, `Violet.Notifications.Twilio` provider projects (one `INotificationChannel` each).
- Hangfire wiring in the API host: SQLite job storage, dashboard behind `RequireSystem`, recurring-job registration on startup.
- EF Core migration adding `DeliveredNotification` and `PhoneVerificationAttempt` tables (supporting idempotency and phone verification; the `NotificationPreference`, `ChannelBinding`, `EventOptOut`, and `ScheduledJob` aggregates are owned by ADR-005's plan).
- Controllers / endpoints: `POST /api/v1/notification-preferences/channels/{channel}/test`, `GET /api/v1/unsubscribe/email?token=…`, `POST /api/v1/webhooks/twilio/stop`, `POST /api/v1/notification-preferences/channels/sms/verify` (request-code and confirm-code).
- Slack OAuth callback handler that persists `slackUserId` into the Slack `ChannelBinding`.
- Razor / MJML email templates for reminder, weekly review, stale-task nudge, deferred-task nudge, test, and verification SMS copy.
- Prometheus metric registrations and a structured-logging enrichment for `userId`, `jobId`, `channel`, `idempotencyKey`.
- Integration tests: dispatcher rules, Hangfire registration, dashboard authorization, webhook signature verification, idempotency replay, unsubscribe token.

## Tasks

### Phase 1 — Foundations and channel abstraction

- [ ] **T1** — Create the `Violet.Notifications` class library and register it in the solution; add the `Channel`, `DeliveryResultKind`, and `DeliveryFailureClass` (`Transient` / `Permanent`) enums.
- [ ] **T2** — Define `OutboundNotification` (subject, short body ≤160 chars, long body, action URL, idempotency key, related entity id, job type) and `DeliveryResult` (kind, provider message id, error code, failure class, retry-after) records.
- [ ] **T3** — Define `INotificationChannel` (with `Kind` and `SendAsync(OutboundNotification, ChannelBinding, CancellationToken)`) and an `AddNotificationChannels` DI extension that uses `AddKeyedScoped<INotificationChannel>(Channel)` keyed on the enum.
- [ ] **T4** — Implement `IIdempotencyKeyFactory.Compute(jobType, userId, relatedEntityId, scheduledForUtc)` returning the deterministic `sha256(...)` hex string per ADR.
- [ ] **T5** — Add the EF Core migration creating `DeliveredNotification` (`Id`, `IdempotencyKey` unique index, `Channel`, `ProviderMessageId`, `SentUtc`, `UserId`) and wire its `DbSet` into the application's `AppDbContext`.
- [ ] **T6** — Implement `IDeliveryLedger` with `TryGetExisting(idempotencyKey)` and `Record(idempotencyKey, channel, providerMessageId, userId)` backed by `DeliveredNotification`; unit-test the unique-index replay path.

### Phase 2 — Provider implementations

- [ ] **T7** — Implement `SendGridEmailChannel.SendAsync` using the SendGrid SDK: per-environment API key from options, dynamic-template id per `OutboundNotification.JobType`, `X-Message-Id` header set to the idempotency key, `List-Unsubscribe` header pointing at the signed unsubscribe URL, visible footer link rendered in the template. Classify SendGrid status codes into transient vs permanent.
- [ ] **T8** — Implement `SlackDmChannel.SendAsync` using the Slack Web API client: call `chat.postMessage` with `channel = ChannelBinding.Address` (`slackUserId`), include action URL as an mrkdwn link; treat `token_revoked` / `account_inactive` / HTTP 403 as permanent + `Channel=Disable`; treat `ratelimited` as transient using Slack's `Retry-After`.
- [ ] **T9** — Implement `TwilioSmsChannel.SendAsync` using the Twilio SDK: set `IdempotencyKey`, body capped at 160 chars (truncate long body), append `Reply STOP to opt out` on the first message of the UTC day for that binding, map Twilio error codes 21211/21614/21610 to permanent + `Channel=Disable`, map 20429 / 5xx to transient.
- [ ] **T10** — Implement the Razor/MJML email templates: `ReminderEmail`, `WeeklyReviewEmail`, `StaleTaskNudgeEmail`, `DeferredTaskNudgeEmail`, `TestDeliveryEmail`, all including the unsubscribe footer and a deep-link button to the action URL.
- [ ] **T11** — Implement `ISlackOAuthService` with `BuildAuthorizeUrl(userId, stateToken)` (scopes `chat:write`, `users.profile:read`) and `HandleCallback(code, state)` that exchanges for the user token, calls `users.profile.get` to capture `slackUserId`, and persists the token + id into the user's Slack `ChannelBinding`.
- [ ] **T12** — Implement `IEmailUnsubscribeTokenService.Issue(userId, bindingId)` and `TryValidate(token)` using HMAC-SHA256 over `{userId|bindingId|expiryUnix}` with a key from options; expiry 30 days; persisted nonce to prevent replay.
- [ ] **T13** — Implement `IPhoneVerificationService` with `RequestCode(bindingId, phoneE164)` (6-digit, 10-minute expiry, Twilio-sent) and `ConfirmCode(bindingId, code)` (max 5 attempts before 24-hour lockout); add `PhoneVerificationAttempt` entity + migration.

### Phase 3 — Dispatcher, scheduler, and job catalogue

- [ ] **T14** — Implement `IPreferenceEvaluator.Evaluate(user, jobType, nowUtc)` returning per-enabled-channel decisions: `Send`, `DeferUntil(utc)` (quiet hours), `SkipDailyCap`, `SkipOptOut`, `SkipDisabled`. Quiet hours computed in the user's `IanaTimeZone` using NodaTime; daily cap counts from `ScheduledJob` rows with `Status=Succeeded` per channel per UTC day.
- [ ] **T15** — Implement `NotificationDispatcher.DispatchAsync(ScheduledJobContext)`: create/update `ScheduledJob` row to `Running`, call `IPreferenceEvaluator`, for each channel resolve the keyed `INotificationChannel`, check `IDeliveryLedger`, render `OutboundNotification`, call `SendAsync`, record success, classify failures, requeue transient via Hangfire, disable channel on permanent failure, write `SkippedByPreference` / `SkippedByQuietHours` / `SkippedByCap` rows where applicable, update the aggregate to `Succeeded` / `Failed`.
- [ ] **T16** — Add Hangfire + SQLite storage to the API host: `services.AddHangfire(cfg => cfg.UseSQLiteStorage(...))`, `services.AddHangfireServer(o => o.WorkerCount = 4)`, retention filters (succeeded 7 days, failed 30 days), structured-logging job filter that adds `userId` / `jobId` / `idempotencyKey` to the log scope.
- [ ] **T17** — Wire the Hangfire dashboard at `/hangfire` behind a `RequireSystemDashboardAuthorizationFilter` that reads the `RequireSystem` policy per ADR-006; add an integration test that asserts an unauthenticated request returns 401/403.
- [ ] **T18** — Implement `SendReminderJob.Execute(userId, todoItemId, scheduledForUtc)`: loads the todo, builds the dispatcher context with `JobType=Reminder`, invokes the dispatcher. Expose `IReminderScheduler.Schedule(userId, todoItemId, whenUtc)` used by the `set_reminder` tool (ADR-001) and by the UI.
- [ ] **T19** — Implement `WeeklyReviewJob.Execute(userId)`: precomputes the review payload (via an `IWeeklyReviewComposer` stub that ADR-001's plan fills in), creates a `Conversation` of `Type=WeeklyReview`, dispatches a notification with a deep link to `/review`.
- [ ] **T20** — Implement `StaleTaskNudgeJob.Execute(userId)`: queries incomplete todos older than `StaleThresholdDays` (config, default 7) with no activity, calls the Haiku scoring hook (`IStaleTaskReasoner` interface; ADR-001 supplies implementation), dispatches one summary notification rather than one per task.
- [ ] **T21** — Implement `DeferredTaskNudgeJob.Execute(todoItemId)`: triggered by domain event when `DeferralCount >= 3`; pulls the prioritization hint from `IPrioritizationReasoner` (ADR-001), dispatches a single notification.
- [ ] **T22** — Implement `PruneConversationsJob.Execute()`: daily system-wide; deletes `Message` rows where `CreatedUtc < UtcNow - 90 days` in batches of 500; writes a `ScheduledJob` row with `UserId=null` for system visibility.
- [ ] **T23** — Implement `RetryFailedDeliveriesJob.Execute()`: every 5 minutes; picks `ScheduledJob` rows in `Failed` with `Attempts < 5` and `NextRetryUtc <= now`, re-enqueues them.
- [ ] **T24** — Add `NotificationRecurringJobRegistrar.RegisterAll()` invoked from `Program.cs` post-build: registers `WeeklyReviewJob` (per-user cron derived from `NotificationPreference.WeeklyReviewDayLocal/TimeLocal`), `StaleTaskNudgeJob` (daily per-user), `PruneConversationsJob` (daily system), `RetryFailedDeliveriesJob` (every 5 min system), all via `RecurringJob.AddOrUpdate` keyed by stable ids so redeploys don't duplicate.
- [ ] **T25** — Configure Hangfire's retry filter globally: exponential backoff 1m / 5m / 30m / 2h / 6h with jitter, max 5 attempts; attach a custom filter that translates `DeliveryFailureClass.Permanent` into "do not retry, disable binding".

### Phase 4 — Endpoints, webhooks, and compliance surface

- [ ] **T26** — Implement `POST /api/v1/notification-preferences/channels/{channel}/test`: validates binding is enabled, constructs a `TestDelivery` `OutboundNotification`, calls the dispatcher with `bypassQuietHours=true` and `bypassDailyCap=true`, returns `202 Accepted` with the `ScheduledJob.Id` in the body.
- [ ] **T27** — Implement `GET /api/v1/unsubscribe/email?token=…`: validates the signed token, disables the user's email `ChannelBinding`, logs a system event visible in preferences, renders a tiny confirmation HTML page. Add a `POST` variant for RFC 8058 one-click (`List-Unsubscribe-Post`).
- [ ] **T28** — Implement `POST /api/v1/webhooks/twilio/stop`: verifies the `X-Twilio-Signature` header against the configured auth token and the exact request URL+body, looks up the `ChannelBinding` by `From` number, disables the SMS channel, writes a system event. Reject unverified requests with 403.
- [ ] **T29** — Implement `POST /api/v1/notification-preferences/channels/sms/request-code` and `POST /api/v1/notification-preferences/channels/sms/confirm-code` backed by `IPhoneVerificationService`; the binding only becomes eligible for sends once verified.
- [ ] **T30** — Implement the Slack OAuth start (`GET /api/v1/notification-preferences/channels/slack/connect`) and callback (`GET /api/v1/notification-preferences/channels/slack/callback`) endpoints wired to `ISlackOAuthService`; on success mark the Slack binding enabled with the captured `slackUserId`.

### Phase 5 — Observability, hardening, and tests

- [ ] **T31** — Register Prometheus metrics: `notification_send_total{job,channel,status}`, `notification_send_duration_seconds{channel}` (histogram), `notification_dead_letter_total{job,channel}`, `notification_provider_error_total{channel,code}`, `hangfire_jobs_in_state{state}` (gauge scraped from `JobStorage.Current.GetMonitoringApi()`). Increment / observe inside the dispatcher and channel implementations.
- [ ] **T32** — Add Serilog enrichment so every log inside a Hangfire job carries `userId`, `jobId`, `channel`, `idempotencyKey` from the dispatcher's log scope; add one end-to-end test that asserts the fields are present on a send log entry.
- [ ] **T33** — Write integration tests for the dispatcher matrix: quiet-hours defer, daily-cap skip, per-event opt-out skip, disabled channel, transient retry, permanent-disable, idempotency replay returns the original delivery. Use fake `INotificationChannel` implementations keyed into DI.
- [ ] **T34** — Write an integration test that asserts a `ScheduledJob` row is visible via `GET /api/v1/scheduled-jobs` for the owning user for each job type in the catalogue (reminder, weekly review, stale, deferred, test delivery).
- [ ] **T35** — Write a contract test that asserts the Twilio STOP webhook rejects an unsigned / wrong-signature request with 403 and accepts a correctly signed one.
- [ ] **T36** — Document provider credential wiring in `appsettings.json` / environment variables (`SendGrid:ApiKey`, `SendGrid:UnsubscribeSigningKey`, `Slack:ClientId`, `Slack:ClientSecret`, `Twilio:AccountSid`, `Twilio:AuthToken`, `Twilio:FromNumber`) with `IOptionsValidateOnStart` so misconfiguration fails at boot, not at first send.

## Done when

- [ ] All tasks above complete
- [ ] ADR's Compliance & Review rules hold
- [ ] Every job in the catalogue writes `ScheduledJob` rows for `Running` / `Succeeded` / `Failed` / `SkippedByPreference` / `SkippedByQuietHours` / `SkippedByCap` outcomes and those rows are returned by `GET /api/v1/scheduled-jobs` for the owning user
- [ ] `INotificationChannel` is the only code path that calls a provider SDK; grepping the repo for `SendGridClient` / `SlackApiClient` / `TwilioClient` outside `Violet.Notifications.*` returns zero hits
- [ ] Hangfire dashboard at `/hangfire` is unreachable without the `RequireSystem` policy (integration test)
- [ ] Every outbound email includes both the `List-Unsubscribe` header and a visible footer link; every first-of-day SMS includes the STOP copy; Slack 403s disable the binding
- [ ] Quiet hours defer (not drop), daily caps skip (not queue), per-event opt-out skips write `SkippedByPreference`
- [ ] Idempotency replay is covered by a test that enqueues the same job twice and asserts one provider call, one `DeliveredNotification` row, one `ScheduledJob.Succeeded`
- [ ] All five Prometheus metrics are emitted by at least one code path and scraped by the `/metrics` endpoint
- [ ] Provider credentials are absent from source and loaded from environment / secrets; `IOptionsValidateOnStart` blocks boot on missing values
