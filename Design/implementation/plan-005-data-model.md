# Implementation Plan — ADR-005: Data Model

**ADR:** [adr-005-data-model.md](../adr-005-data-model.md)
**Depends on plans for:** ADR-003 (Architecture Overview — project layout, layering, stack bootstrap)
**Feeds into plans for:** ADR-006 (Authentication & Multi-tenancy — consumes `OwnerId` column and global query filter hook), ADR-007 (Backend API — consumes aggregate shapes for DTO mapping), ADR-001 (Conversational Agent — consumes `Conversation`/`Message` persistence), ADR-002 (Notifications & Scheduling — consumes `NotificationPreference`, `ChannelBinding`, `ScheduledJob`)

## Scope recap

Establish the persistent shape of the Violet task manager: EF Core 8 DbContext, aggregate root entities (`User`, `TodoList`, `TodoItem`, `Goal`, `Conversation`/`Message`, `NotificationPreference`/`ChannelBinding`, `ScheduledJob`), a shared `Entity` base with UUIDv7 `Id` plus `CreatedAt`/`UpdatedAt`, an `OwnerId` column on every user-scoped aggregate root, the index set aligned to documented read paths, EF Core migrations targeting SQLite (with a PostgreSQL migration path), a `SaveChangesAsync` interceptor that stamps audit fields, and the hook point for ADR-006's global query filter. Hard deletes only — no `IsDeleted`, no `RowVersion`. Seeding is limited to enum lookups if any are added later.

## Deliverables

- `Violet.Domain` project with `Entity` base class, aggregate root entity classes, value-object-backed enums (`Priority`, `MessageRole`, `Channel`, `GoalStatus`, `ScheduledJobType`, `ScheduledJobStatus`), and a `IGuidGenerator` abstraction.
- `Violet.Infrastructure.Persistence` project containing `VioletDbContext`, one `IEntityTypeConfiguration<T>` per aggregate, a UUIDv7 `IGuidGenerator` implementation, a `AuditFieldInterceptor` for `CreatedAt`/`UpdatedAt`, and a `ICurrentUserAccessor` seam consumed by the global query filter (populated by ADR-006).
- Initial EF Core migration (`InitialCreate`) targeting SQLite, producing the full schema with declared indexes and FKs; migration policy wired so non-prod auto-applies and prod runs `dotnet ef database update` out-of-band.
- Integration test project (`Violet.Infrastructure.Persistence.Tests`) using SQLite in-memory or a temp file DB, with tests covering audit-stamping, UUIDv7 generation, index presence (via migration metadata), and a cross-tenant isolation test that proves the global query filter hides User A's data from User B.
- Short developer README in `Violet.Infrastructure.Persistence` describing how to add a new migration and how to add a new aggregate (update entity, configuration, index list, query filter registration).

## Tasks

### Phase 1 — Foundations

- [ ] **T1** — Add `Violet.Domain` class library (net8.0) and `Violet.Infrastructure.Persistence` class library referencing `Violet.Domain`, `Microsoft.EntityFrameworkCore` 8.x, `Microsoft.EntityFrameworkCore.Sqlite` 8.x, and `Microsoft.EntityFrameworkCore.Relational` 8.x.
- [ ] **T2** — Create `Entity` abstract base in `Violet.Domain/Common/Entity.cs` with `Id : Guid`, `CreatedAt : DateTime`, `UpdatedAt : DateTime` (all `protected set`) and a protected parameterless constructor.
- [ ] **T3** — Define `IGuidGenerator` in `Violet.Domain/Abstractions/IGuidGenerator.cs` with `Guid NewId()`; add `UuidV7Generator : IGuidGenerator` in `Violet.Infrastructure.Persistence/Identity/UuidV7Generator.cs` implementing RFC 9562 UUIDv7 (time-ordered, 48-bit Unix-ms prefix, random tail).
- [ ] **T4** — Add enum types `Priority`, `MessageRole`, `Channel`, `GoalStatus`, `ScheduledJobType`, `ScheduledJobStatus` in `Violet.Domain/Enums/` with explicit numeric values matching the ADR table.
- [ ] **T5** — Add `ICurrentUserAccessor` seam in `Violet.Domain/Abstractions/ICurrentUserAccessor.cs` exposing `Guid? UserId { get; }` (implementation lives in ADR-006; persistence layer consumes the interface only).

### Phase 2 — Aggregate entities

- [ ] **T6** — Create `User` aggregate in `Violet.Domain/Users/User.cs` with `DisplayName`, `Email`, `IanaTimeZone`, and an `ExternalIdentity` child entity `{ Provider, ProviderUserId, EmailAtProvider }` exposed via a read-only collection with add/remove methods on `User`.
- [ ] **T7** — Create `TodoList` aggregate in `Violet.Domain/Todos/TodoList.cs` with `OwnerId`, `Name`, `Description`, `ColorHex` (nullable), and a private constructor plus a static `Create(Guid ownerId, string name, ...)` factory.
- [ ] **T8** — Create `TodoItem` aggregate in `Violet.Domain/Todos/TodoItem.cs` with `OwnerId`, `ListId : Guid?`, `GoalId : Guid?`, `Title (≤ 200)`, `Description`, `IsCompleted`, `CompletedAt : DateTime?`, `Priority`, `DueDate : DateTime?`, `SortOrder : int`, `DeferralCount : int (>=0)`, plus domain methods `Complete()`, `Reopen()`, `Defer(DateTime newDue)` that encapsulate state transitions.
- [ ] **T9** — Create `Goal` aggregate in `Violet.Domain/Goals/Goal.cs` with `OwnerId`, `Title`, `Description`, `TargetDate : DateTime?`, `Status : GoalStatus`, `LastDecomposedAt : DateTime?` and transition methods `MarkAchieved()`, `Abandon()`, `RecordDecomposition(DateTime utcNow)`.
- [ ] **T10** — Create `Conversation` aggregate in `Violet.Domain/Conversations/Conversation.cs` with `OwnerId`, `StartedAt`, `LastMessageAt`, and a `Message` child `{ Role, Content, TokensIn, TokensOut, ToolCallsJson, CreatedAt }`; expose `IReadOnlyList<Message> Messages` and an `AppendMessage(...)` method that updates `LastMessageAt`.
- [ ] **T11** — Create `NotificationPreference` aggregate in `Violet.Domain/Notifications/NotificationPreference.cs` with `OwnerId` and a `ChannelBinding` child `{ Channel, IsEnabled, Address, QuietHoursStartLocal, QuietHoursEndLocal, DailyCap }`; enforce at-most-one binding per `Channel` through an `Upsert(Channel, ...)` method.
- [ ] **T12** — Create `ScheduledJob` aggregate in `Violet.Domain/Scheduling/ScheduledJob.cs` with `OwnerId`, `HangfireJobId : string?`, `JobType`, `ScheduledFor`, `Status`, `RelatedEntityId : Guid?`, and transition methods `MarkRunning()`, `MarkSucceeded()`, `MarkFailed()`, `MarkCancelled()`.

### Phase 3 — EF Core wiring

- [ ] **T13** — Create `VioletDbContext : DbContext` in `Violet.Infrastructure.Persistence/VioletDbContext.cs` with `DbSet<T>` properties for every aggregate root and `OnModelCreating` that calls `modelBuilder.ApplyConfigurationsFromAssembly(typeof(VioletDbContext).Assembly)`.
- [ ] **T14** — Add `UserConfiguration` in `Violet.Infrastructure.Persistence/Configurations/UserConfiguration.cs` mapping `User` + owned `ExternalIdentity` collection, unique index on `Email`, unique composite index on `ExternalIdentity.(Provider, ProviderUserId)`.
- [ ] **T15** — Add `TodoListConfiguration` mapping `TodoList` with `ColorHex` nullable, max-length on `Name`/`ColorHex`, and index `(OwnerId)`.
- [ ] **T16** — Add `TodoItemConfiguration` mapping `TodoItem` with `Title` max-length 200, `Description` as text, `Priority` via `HasConversion<int>()`, FKs on `ListId` (nullable, `OnDelete SetNull`) and `GoalId` (nullable, `OnDelete SetNull`), and indexes `(OwnerId, ListId)`, `(OwnerId, IsCompleted, DueDate)`, `(OwnerId, GoalId)`.
- [ ] **T17** — Add `GoalConfiguration` mapping `Goal` with `Status` via `HasConversion<int>()`, FK from `TodoItem.GoalId`, and index `(OwnerId, Status)`.
- [ ] **T18** — Add `ConversationConfiguration` + `MessageConfiguration` mapping `Conversation` with an owned/related `Message` collection, `Content` as text (`nvarchar(max)`/`TEXT`), `Role` via `HasConversion<int>()`, indexes `Conversation (OwnerId, LastMessageAt DESC)` and `Message (ConversationId, CreatedAt)`, with `OnDelete Cascade` from `Conversation` to `Message`.
- [ ] **T19** — Add `NotificationPreferenceConfiguration` + `ChannelBindingConfiguration` mapping the aggregate, `Channel` via `HasConversion<int>()`, unique index on `NotificationPreference.OwnerId`, unique composite index on `ChannelBinding (NotificationPreferenceId, Channel)`.
- [ ] **T20** — Add `ScheduledJobConfiguration` mapping `ScheduledJob`, `JobType`/`Status` via `HasConversion<int>()`, indexes `(OwnerId, ScheduledFor)` and `(Status, ScheduledFor)`.
- [ ] **T21** — Implement `AuditFieldInterceptor : SaveChangesInterceptor` in `Violet.Infrastructure.Persistence/Interceptors/` that stamps `CreatedAt = UpdatedAt = DateTime.UtcNow` on `Added` entries and `UpdatedAt = DateTime.UtcNow` on `Modified` entries for any `Entity` subtype; register it via `optionsBuilder.AddInterceptors(...)`.
- [ ] **T22** — Wire `IGuidGenerator` so new aggregate roots receive a UUIDv7 `Id` on construction (either inject generator into factory methods or pre-populate via an `ISaveChangesInterceptor` that assigns `Id` on `Added` entries when `Id == Guid.Empty`); document the chosen approach in an XML doc comment on `Entity.Id`.

### Phase 4 — Multi-tenancy seam and migration

- [ ] **T23** — Register a global query filter in `VioletDbContext.OnModelCreating` for every user-scoped aggregate root (`TodoList`, `TodoItem`, `Goal`, `Conversation`, `NotificationPreference`, `ScheduledJob`) of the form `b => b.OwnerId == _currentUser.UserId`, reading from the injected `ICurrentUserAccessor`; `User` itself is exempt.
- [ ] **T24** — Add a `DependencyInjection.cs` extension in `Violet.Infrastructure.Persistence` exposing `AddVioletPersistence(this IServiceCollection, string connectionString)` that registers `VioletDbContext` with SQLite, `IGuidGenerator -> UuidV7Generator`, and the audit interceptor; wire it into the API composition root.
- [ ] **T25** — Generate the initial migration via `dotnet ef migrations add InitialCreate --project Violet.Infrastructure.Persistence --startup-project Violet.Api` and commit both the migration files and `VioletDbContextModelSnapshot.cs`.
- [ ] **T26** — Add startup logic in `Violet.Api/Program.cs` that calls `context.Database.MigrateAsync()` only when `env.IsDevelopment() || env.IsEnvironment("Test")`; document the prod `dotnet ef database update` CI/CD step in the persistence README.

### Phase 5 — Tests and documentation

- [ ] **T27** — Add `Violet.Infrastructure.Persistence.Tests` (xUnit) with a `DbContextFixture` that spins up a fresh SQLite file DB per test class and applies migrations.
- [ ] **T28** — Add `AuditFieldInterceptorTests` verifying `CreatedAt`/`UpdatedAt` are stamped on insert, only `UpdatedAt` advances on update, and both are UTC.
- [ ] **T29** — Add `UuidV7GeneratorTests` asserting monotonic ordering across 1,000 generated values within the same millisecond, correct version nibble (`0x7`), and correct variant bits.
- [ ] **T30** — Add `GlobalQueryFilterTests` that seeds two users with their own `TodoItem`s, swaps the `ICurrentUserAccessor` between them, and asserts each user's `DbSet<TodoItem>` query returns only their rows (including when joined via `TodoList`); also assert `IgnoreQueryFilters()` surfaces both rows (proving the filter is the only thing hiding them).
- [ ] **T31** — Add `IndexMetadataTests` that load the `IModel` from the context and assert every index documented in ADR-005 exists with the expected column order and uniqueness flag, so dropping an index in a later PR fails CI.
- [ ] **T32** — Write `Violet.Infrastructure.Persistence/README.md` covering: how to add a new migration, how to add a new aggregate (entity + configuration + index + query filter registration + test), the dev-vs-prod migration policy, and the PostgreSQL migration checklist.

## Done when

- [ ] All tasks above complete.
- [ ] ADR's Compliance & Review rules hold: no `IsDeleted`/`DeletedAt`/`RowVersion` columns anywhere in the model; no sequential/int keys; no navigation properties cross aggregate boundaries (cross-aggregate references are by `Guid` FK only); every user-scoped aggregate root has an `OwnerId` column; `User` is the only root without one.
- [ ] Every user-scoped aggregate has an `(OwnerId, ...)` index covering its primary read path, verified by `IndexMetadataTests`.
- [ ] All primary keys are server-assigned UUIDv7 via `IGuidGenerator`; no code path accepts an `Id` from the client.
- [ ] `CreatedAt`/`UpdatedAt` are stamped automatically by `AuditFieldInterceptor` on every `SaveChangesAsync`, verified by `AuditFieldInterceptorTests`.
- [ ] Global query filter proven via `GlobalQueryFilterTests` — a user cannot read another user's tasks, goals, lists, conversations, notification preferences, or scheduled jobs through ordinary `DbSet` queries.
- [ ] `dotnet ef migrations add` on a clean checkout produces an empty diff (schema matches the snapshot).
- [ ] API container does not auto-migrate in production; non-prod auto-migrates on startup.
