# Violet.Infrastructure.Persistence

This folder owns Violet's persistent shape: the `VioletDbContext`, one
`IEntityTypeConfiguration<T>` per aggregate, the UUIDv7 id generator, the
audit-stamping `SaveChangesAsync` interceptor, and the hook point for the
global query filter that pins every user-scoped read to the current user.

The normative design lives in [`adr-005-data-model.md`](../../../../../Design/adr-005-data-model.md)
and the corresponding plan in
[`plan-005-data-model.md`](../../../../../Design/implementation/plan-005-data-model.md).
This README is operational: it explains how to add a migration, add a new
aggregate, and run the prod migration step.

---

## Toolchain

- **.NET 8** — all projects use TFM `net8.0` (ASP.NET Core 8, EF Core 8, etc.). Local and CI `dotnet` use the policy in the repository root [`global.json`](../../../../global.json). Container image builds use the `sdk:8.0` image in the API [`Dockerfile`](../../Violet.Api/Dockerfile).
- `dotnet-ef` 8.0.10 pinned via `.config/dotnet-tools.json`. Run
  `dotnet tool restore` at the repo root before any `dotnet ef` command.
- SQLite for dev/test; a PostgreSQL migration path is explicitly open — see
  the checklist at the bottom of this document.

---

## Adding a new migration

From the repository root:

```bash
dotnet tool restore
dotnet ef migrations add <MigrationName> \
  --project src/backend/Violet.Infrastructure \
  --startup-project src/backend/Violet.Api \
  --context VioletDbContext
```

Commit both the `Migrations/<timestamp>_<name>.cs` file, its
`.Designer.cs`, and the updated `VioletDbContextModelSnapshot.cs`.

### Verifying you didn't drift

If you think a change *shouldn't* touch the schema, prove it:

```bash
dotnet ef migrations add VerifySchemaUnchanged \
  --project src/backend/Violet.Infrastructure \
  --startup-project src/backend/Violet.Api \
  --context VioletDbContext
```

Open the generated `.cs` — a clean diff produces an empty `Up` / `Down`.
Then remove the probe:

```bash
dotnet ef migrations remove \
  --project src/backend/Violet.Infrastructure \
  --startup-project src/backend/Violet.Api \
  --context VioletDbContext
```

If the probe is non-empty, something you changed altered the model. Review
the diff, commit it as a real migration, or revert whatever drifted.

---

## Adding a new aggregate

ADR-005's invariants make this a checklist, not an art form.

1. **Entity.** Place the root under `src/backend/Violet.Domain/<Area>/`.
   Inherit `Violet.Domain.Common.Entity`. If it is user-scoped, add a
   `public Guid OwnerId { get; private set; }` column. `User` is the only
   aggregate today that is *not* user-scoped.
2. **Factory + domain methods.** Private parameterless constructor (for
   EF Core), private state-bearing constructor, and a public static `Create`
   factory. All state transitions go through named methods that enforce
   invariants (see `TodoItem.Complete` / `Reopen` / `Defer`).
3. **Configuration.** Add a
   `Violet.Infrastructure.Persistence.Configurations.<Name>Configuration`
   implementing `IEntityTypeConfiguration<T>`. Map the table, column types,
   max lengths, any enum conversions via `HasConversion<int>()`, and the
   `(OwnerId, ...)`-prefixed indexes that match the read paths you know
   this aggregate will see.
4. **DbSet.** Add a `public DbSet<T> Ts => Set<T>();` property on
   `VioletDbContext`.
5. **Global query filter.** In `VioletDbContext.OnModelCreating`, add
   `modelBuilder.Entity<T>().HasQueryFilter(x => x.OwnerId == _currentUser.UserId);`.
6. **Index metadata test.** Extend `IndexMetadataTests` with one `[Fact]`
   per index you added so a future PR that drops it fails CI.
7. **Migration.** Follow the "Adding a new migration" steps above.

---

## Dev vs. prod migration policy

- **Development / Test** environments auto-migrate on startup:
  `VioletDbContext.Database.MigrateAsync()` is called from
  `Program.cs` when `IsDevelopment()` or `IsEnvironment("Test")`.
- **Production** containers do **not** auto-migrate. The API container
  starts only after a separate CI/CD step runs:

  ```bash
  dotnet tool restore
  dotnet ef database update \
    --project src/backend/Violet.Infrastructure \
    --startup-project src/backend/Violet.Api \
    --context VioletDbContext \
    --connection "$PROD_CONNECTION_STRING"
  ```

  This separates schema change from deploy: a bad migration fails the
  migrate job, not the app boot, and the previous image keeps serving.

---

## PostgreSQL migration checklist

Everything here is intentionally kept SQLite-compatible today, with one eye
on Postgres. When we move:

- [ ] Swap the provider package (`Microsoft.EntityFrameworkCore.Sqlite` ->
      `Npgsql.EntityFrameworkCore.PostgreSQL`) and the
      `UseSqlite(...)` call in `DependencyInjection.AddVioletPersistence`.
- [ ] Regenerate an initial `InitialCreate` migration targeting Postgres in
      a sibling folder (e.g. `Migrations/Postgres/`) and wire the context to
      pick the right migration assembly via `MigrationsHistoryTable` +
      `options.UseNpgsql(cs, o => o.MigrationsAssembly(...))`.
- [ ] Re-run `IndexMetadataTests` against Postgres to confirm every index
      in ADR-005 survived the provider change.
- [ ] Confirm `TEXT` columns map to `text` (not `varchar(n)`) — we rely on
      this for unbounded `Message.Content` and entity descriptions.
- [ ] Confirm `Guid` columns map to `uuid`, not `bytea`. Adjust
      `HasColumnType("uuid")` on identifier properties if needed.
- [ ] Audit every `DateTime` column — Postgres strongly prefers
      `timestamp with time zone`; ensure all of ours were saved as UTC.
- [ ] Update the prod migration step in CI to run against the new provider.

---

## Current schema at a glance

Aggregate roots: `User`, `TodoList`, `TodoItem`, `Goal`, `Conversation`
(+ owned `Message`), `NotificationPreference` (+ owned `ChannelBinding`),
`ScheduledJob`. Every one except `User` carries `OwnerId` and is guarded by
the global query filter.

Indexes, exactly as pinned by `IndexMetadataTests`:

| Entity                   | Index                                              | Unique |
|--------------------------|----------------------------------------------------|--------|
| `User`                   | `(Email)`                                          | yes    |
| `ExternalIdentity`       | `(Provider, ProviderUserId)`                       | yes    |
| `TodoList`               | `(OwnerId)`                                        | no     |
| `TodoItem`               | `(OwnerId, ListId)`                                | no     |
| `TodoItem`               | `(OwnerId, IsCompleted, DueDate)`                  | no     |
| `TodoItem`               | `(OwnerId, GoalId)`                                | no     |
| `Goal`                   | `(OwnerId, Status)`                                | no     |
| `Conversation`           | `(OwnerId, LastMessageAt DESC)`                    | no     |
| `Message`                | `(ConversationId, CreatedAt)`                      | no     |
| `NotificationPreference` | `(OwnerId)`                                        | yes    |
| `ChannelBinding`         | `(NotificationPreferenceId, Channel)`              | yes    |
| `ScheduledJob`           | `(OwnerId, ScheduledFor)`                          | no     |
| `ScheduledJob`           | `(Status, ScheduledFor)`                           | no     |
