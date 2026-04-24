# ADR-005: Data Model

**Status:** Accepted
**Date:** 2026-04-18

## Context

[`features.md`](features.md) commits us to:

- Per-user task data with strict isolation (Area E).
- Goals decomposed into todos (Area B).
- Conversation history with the agent (Area A).
- User-specific notification channels and preferences (Area D).
- Scheduled work for nudges and the weekly review (Area C).

This ADR fixes the **persistent shape** that makes all of that possible. It owns aggregate boundaries, identifiers, audit fields, and the multi-tenancy column. It does **not** own:

- *How* `OwnerId` is populated or filtered — that's [ADR-006](adr-006-authentication-and-multi-tenancy.md).
- HTTP wire shapes (DTOs) — those belong to [ADR-007](adr-007-backend-api.md).
- Agent prompt or tool definitions — those belong to [ADR-001](adr-001-conversational-agent.md).
- Notification delivery — that's [ADR-002](adr-002-notifications-and-scheduling.md).

The pitch explicitly excludes audit history, soft-delete-with-undo, and offline editing. This ADR honors that: **no `IsDeleted` column, no `RowVersion` column, hard deletes only.** Those concerns live in `features.md`'s "Future / Deferred" list.

## Decision

### Aggregates

| Aggregate root | Children / parts | Notes |
|----------------|------------------|-------|
| `User` | `ExternalIdentity` (per OAuth provider) | The tenant unit. Created on first OAuth login (see ADR-006). |
| `TodoList` | — | Owned by a User. A null `ListId` on a `TodoItem` means "inbox". |
| `TodoItem` | — | Owned by a User; optionally linked to a `TodoList` and/or a `Goal`. |
| `Goal` | — | Owned by a User. The agent decomposes a Goal into TodoItems (parent FK on TodoItem). |
| `Conversation` | `Message` (ordered) | Per-user agent chat history. |
| `NotificationPreference` | `ChannelBinding` (one per channel) | Singleton per User; controls Area D delivery. |
| `ScheduledJob` | — | Lightweight pointer row mirrored from Hangfire for query/audit. Owned by Hangfire's job tables; this row exists for user-facing introspection ("what's queued for me?"). |

Aggregate roots are the only legal entry point for writes. References *across* aggregates are by ID only — no navigation properties spanning aggregate boundaries. (Within an aggregate, navigation properties are fine: `Conversation.Messages`.)

### Identifiers

- All primary keys are `Guid` stored as **UUIDv7** (time-ordered, index-friendly).
- Generated server-side, never accepted from the client.
- A single `IGuidGenerator` interface in the Application layer; the production implementation returns UUIDv7. Tests substitute a deterministic generator.

### Base entity

Every aggregate root inherits:

```csharp
public abstract class Entity
{
    public Guid Id { get; protected set; }
    public DateTime CreatedAt { get; protected set; }   // UTC, set in SaveChangesAsync
    public DateTime UpdatedAt { get; protected set; }   // UTC, set in SaveChangesAsync
}
```

Every **user-scoped** aggregate root additionally has:

```csharp
public Guid OwnerId { get; protected set; }   // FK -> User.Id
```

`User` itself does not carry `OwnerId` (it is the owner). `ScheduledJob` does carry `OwnerId` because users need to see only their own queued work.

`CreatedAt` / `UpdatedAt` are **not** an audit log — they are debugging/operational signals. The pitch's "audit history" exclusion concerns end-user-visible activity tracking; that is deferred (`features.md` Future list).

### Value objects and enums

| Type | Backing | Notes |
|------|---------|-------|
| `Priority` | `int` enum: `None=0, Low=1, Medium=2, High=3` | Used by TodoItem. |
| `DueDate` | `DateTime?` (UTC) + the User's `IanaTimeZone` for resolution | Stored UTC; "due today" semantics resolve against the User's TZ. |
| `MessageRole` | `int` enum: `User=0, Assistant=1, Tool=2, System=3` | Used by `Message`. |
| `Channel` | `int` enum: `Email=0, Slack=1, Sms=2` | Used by `ChannelBinding` and outbound jobs. |

Enums use `HasConversion<int>()` so values are stable across language versions.

### Per-aggregate columns

Only columns that materially shape later ADRs are listed. Standard `BaseEntity` fields are implied.

**User**
- `IanaTimeZone` (string, e.g. `Europe/London`) — required for due-date resolution and quiet hours.
- `DisplayName`, `Email` (string) — populated from the OAuth profile.
- Children: `ExternalIdentity { Provider, ProviderUserId, EmailAtProvider }` — composite uniqueness on `(Provider, ProviderUserId)`.

**TodoList**
- `Name`, `Description`, `ColorHex` (nullable).

**TodoItem**
- `ListId` (FK → TodoList, nullable — null means inbox)
- `GoalId` (FK → Goal, nullable — set when produced by goal decomposition)
- `Title` (≤ 200 chars), `Description` (text)
- `IsCompleted` (bool), `CompletedAt` (DateTime?, UTC)
- `Priority`, `DueDate`
- `SortOrder` (int, manual reordering within a list)
- `DeferralCount` (int, ≥ 0) — incremented when a user pushes the due date forward; powers the prioritization hint and the deferred-task nudge.

**Goal**
- `Title`, `Description`
- `TargetDate` (DateTime?, UTC, nullable)
- `Status` (enum: `Active`, `Achieved`, `Abandoned`)
- `LastDecomposedAt` (DateTime?, UTC) — used by the agent to avoid re-decomposing on every chat turn.

**Conversation**
- `StartedAt`, `LastMessageAt`
- Children: `Message { Role, Content (text), TokensIn, TokensOut, ToolCallsJson, CreatedAt }`
- `Message.Content` may exceed varchar limits → use `TEXT` / `NTEXT` / `nvarchar(max)` per provider.
- Default retention: **90 days** of messages per user (see ADR-001); a recurring Hangfire job prunes older rows.

**NotificationPreference** (one per User)
- Children: `ChannelBinding { Channel, IsEnabled, Address (e.g. email or phone or slackUserId), QuietHoursStartLocal, QuietHoursEndLocal, DailyCap }`
- Composite uniqueness on `(OwnerId, Channel)`.

**ScheduledJob** (mirror row)
- `HangfireJobId` (string, nullable — null while queued before Hangfire assigns one)
- `JobType` (enum: `SendReminder`, `WeeklyReview`, `StaleTaskNudge`, `DeferredTaskNudge`, `PruneConversations`)
- `ScheduledFor` (DateTime, UTC)
- `Status` (enum: `Pending`, `Running`, `Succeeded`, `Failed`, `Cancelled`)
- `RelatedEntityId` (Guid?, e.g. the TodoItem the reminder is for)

### Indexes

Aligned to the queries the rest of the design will issue. Owner-prefixed because the global query filter (ADR-006) pins every read to one User.

- `User`: unique on `Email` (nullable); unique on `(ExternalIdentity.Provider, ExternalIdentity.ProviderUserId)`.
- `TodoList`: `(OwnerId)`.
- `TodoItem`: `(OwnerId, ListId)`, `(OwnerId, IsCompleted, DueDate)`, `(OwnerId, GoalId)`.
- `Goal`: `(OwnerId, Status)`.
- `Conversation`: `(OwnerId, LastMessageAt DESC)` for "show my recent chats".
- `Message`: `(ConversationId, CreatedAt)` — within an aggregate, no need to prefix OwnerId.
- `NotificationPreference`: unique on `OwnerId`.
- `ChannelBinding`: unique on `(NotificationPreferenceId, Channel)`.
- `ScheduledJob`: `(OwnerId, ScheduledFor)`, `(Status, ScheduledFor)` for the worker to claim due jobs.

### Migrations and seeding

- EF Core migrations are the source of truth for schema. Generated via `dotnet ef migrations add` and committed to source.
- Migrations run on application start in non-production environments. In production they run as a separate `dotnet ef database update` step in CI/CD; the API container does **not** auto-migrate.
- Seeding is limited to enum lookup tables (if any are added later). No demo Users, no fixture data — every User comes from a real OAuth login.

### Concurrency

No `RowVersion` / `[Timestamp]` column. Pitch excludes offline editing and audit history; the only multi-device scenario in v1 is the same User on two browsers, where last-write-wins is acceptable. This decision is revisited the moment we add live multi-device sync (Future / Deferred).

### Soft delete

None. Hard deletes only. Pitch excludes audit history; a future "trash" feature will reintroduce soft delete with a real UX, not as ambient infrastructure.

## Rationale

- **UUIDv7 over sequential int.** Multi-tenant systems leak information through monotonic IDs (you can guess your neighbor's record count). UUIDv7 preserves index locality (unlike UUIDv4) without that leak.
- **`OwnerId` on every user-scoped aggregate root, not derived through navigation.** A direct column makes the EF Core global query filter trivial (`b => b.OwnerId == _currentUser.Id`) and lets every index lead with `OwnerId`. Deriving ownership through joins would be both slower and easier to bypass.
- **Aggregate boundaries kept small.** Each root owns only what is mutated together transactionally. Cross-aggregate links use IDs so we can later split storage if a single aggregate outgrows SQLite.
- **Hard delete now.** Soft-delete-with-undo is product UX, not infrastructure. Adding `IsDeleted` "just in case" forces every query to remember the filter and every report to special-case it. The cost of adding it later (one migration, one filter) is lower than the cost of carrying it dormant.
- **No `RowVersion`.** Same logic — deferred until live multi-device sync is committed scope.
- **Conversation persisted, not memory-only.** The agent's prioritization hints and weekly review draw on chat context; losing it on restart breaks Area B and Area C features.

## Consequences

### Positive

- Every read is naturally scoped by `OwnerId`; combined with ADR-006's query filter, cross-tenant leaks become a *type-system* impossibility for ordinary queries.
- The schema is small enough to read in one sitting — easier to onboard contributors and easier to migrate to PostgreSQL when needed.
- Indexes are demonstrably aligned with the queries the rest of the system issues, so we don't ship a v1 with quietly-broken read performance.

### Negative

- Hard delete means accidental deletion is unrecoverable from the UI alone. Mitigation: a confirmation dialog (frontend concern, ADR-008) and DB backups (operational concern, out of scope here).
- No `RowVersion` means the second concurrent edit on a TodoItem from the same user wins silently. Acceptable for v1; revisit at multi-device sync.
- The `ScheduledJob` mirror row duplicates state Hangfire already tracks. The duplication is intentional (user-facing read-side; Hangfire's tables are not user-shaped) but creates a small consistency window if a job fails between the two writes. The Hangfire job itself updates the mirror as its first and last steps to keep the window short.

## Alternatives Considered

- **Soft delete + RowVersion as ambient defaults.** Rejected — violates YAGNI for v1 scope and pre-decides a UX (trash, conflict-resolution UI) that the pitch hasn't asked for.
- **`int` primary keys.** Rejected — leaks tenant cardinality, breaks for distributed ID generation later.
- **Event sourcing.** Rejected — wildly oversized for a single-user task tracker; reconsidered if/when audit history becomes a feature.
- **Separate audit table.** Rejected — same reason; explicitly out of scope per the pitch.
- **Conversation as ephemeral / Redis-only.** Rejected — Area B and Area C features need historical context; Redis adds an operational dependency for a use case SQL handles fine at v1 scale.
- **One `Item` aggregate covering both `TodoItem` and "Goal-step".** Rejected — Goals have their own lifecycle (`Active`/`Achieved`/`Abandoned`) and target dates that don't fit on a TodoItem.

## Compliance & Review

This ADR owns:

- Aggregate boundaries
- Identifier strategy (UUIDv7, server-assigned)
- `BaseEntity` fields (`Id`, `CreatedAt`, `UpdatedAt`)
- `OwnerId` *column* on every user-scoped aggregate (enforcement is ADR-006)
- Value objects and enums listed above
- Index strategy
- Migration policy
- Hard-delete-only policy

A PR may not, without amending this ADR:

- Introduce `IsDeleted`, `DeletedAt`, `RowVersion`, or any audit-trail column.
- Add a new aggregate root without an `OwnerId` (unless it is itself the tenant — only `User` qualifies today).
- Use sequential or auto-increment integer keys.
- Add a navigation property crossing aggregate boundaries.

A PR adding a new aggregate must update the table above, add the appropriate `(OwnerId, …)` indexes, and confirm the new entity is covered by the global query filter described in ADR-006.
