# Invariants

Each bullet under an ADR's *Compliance & Review* section names a rule ("A PR must have an integration test asserting X"). Every such rule gets a row here pointing at the concrete test that proves it. CI fails if an ADR has a rule without a row.

**How to add a row:** when you land the test, add it under the matching ADR subsection with the test's fully-qualified method name and the file it lives in.

> Rows are filled as tests land; `_TBD_` means the rule is not yet covered by an automated check in-repo.

---

## ADR-001 — Conversational Agent

| Rule | Test method | File |
|------|-------------|------|
| Tools are HTTP adapters against `/api/v1/*` — no direct DB imports in Python | _TBD_ | _TBD_ |
| No tool uses `AGENT_SERVICE_TOKEN` to reach a non-`/internal/*` path | _TBD_ | _TBD_ |
| No log line contains raw prompt/completion text | _TBD_ | _TBD_ |
| Cross-user isolation on tool calls (User A cannot reach User B's data) | _TBD_ | _TBD_ |
| Disconnect mid-stream persists `Status=Truncated` | _TBD_ | _TBD_ |
| SSE event vocabulary matches ADR-007 contract | `SseChatContractTests` fixture | `src/agent/tests/contract/` (consumer), `src/backend/Violet.Api.Tests/Contract/SseChatContractTests.cs` (producer) |

## ADR-002 — Notifications & Scheduling

| Rule | Test method | File |
|------|-------------|------|
| Twilio STOP webhook rejects unsigned requests with 403 | _TBD_ | _TBD_ |
| SendGrid delivery retries with exponential backoff, gives up after N | _TBD_ | _TBD_ |
| Slack DM uses the user's OAuth grant, never a bot token | _TBD_ | _TBD_ |

## ADR-003 — Architecture Overview

| Rule | Test method | File |
|------|-------------|------|
| No new top-level dependency outside the stack table lands without amending this ADR | _CI grep check_ | `.github/workflows/ci-adr-compliance.yml` |

## ADR-004 — Visual Design

| Rule | Test method | File |
|------|-------------|------|
| No raw hex / rgb / hsl outside tokens.css | _TBD (stylelint rule)_ | _TBD_ |
| Every `--fg-N` on `--bg` pairing clears WCAG 2.1 AA contrast | _TBD_ | _TBD_ |
| `:focus-visible` not overridden | _TBD_ | _TBD_ |
| No motion longer than `--dur-page` without `prefers-reduced-motion` override | _TBD_ | _TBD_ |

## ADR-005 — Data Model

| Rule | Test method | File |
|------|-------------|------|
| Every user-scoped aggregate has an `(OwnerId, …)` index | Multiple `*_Has_*_Index` facts (e.g. `TodoList_Has_OwnerId_Index`, `Conversation_Has_OwnerId_LastMessageAt_Desc_Index`) | `src/backend/Violet.Infrastructure.Tests/IndexMetadataTests.cs` |
| Global query filter prevents User A from reading User B's rows | `Queries_Only_Return_Current_Users_Rows` | `src/backend/Violet.Infrastructure.Tests/GlobalQueryFilterTests.cs` |
| `OwnerId = Guid.Empty` inserts auto-stamp from `ICurrentUser` | `Insert_With_Empty_OwnerId_Is_Stamped_To_CurrentUser` | `src/backend/Violet.Infrastructure.Tests/SaveChangesOwnershipTests.cs` |
| `OwnerId` set to another user's id throws on `SaveChangesAsync` | `Insert_With_Mismatching_OwnerId_Throws` | `src/backend/Violet.Infrastructure.Tests/SaveChangesOwnershipTests.cs` |

## ADR-006 — Authentication & Multi-tenancy

| Rule | Test method | File |
|------|-------------|------|
| User A cannot GET/PATCH/DELETE User B's `TodoItem` | `UserB_Cannot_See_Or_Own_UserA_List` | `src/backend/Violet.Api.Tests/Auth/CrossUserIsolationTests.cs` |
| Auth0 sign-in invariants (resolver-level) | `First_Login_Creates_User_And_ExternalIdentity`; `Repeat_Login_Refreshes_Email_At_Provider_But_Reuses_User` | `src/backend/Violet.Api.Tests/Auth/Auth0SignInFlowTests.cs` |
| Account linking by verified email does not duplicate User | `Second_Auth0_Subject_Same_Verified_Email_Links_Without_Duplicate_User` | `src/backend/Violet.Api.Tests/Auth/Auth0SignInFlowTests.cs` |
| `IgnoreQueryFilters` only used in whitelisted call sites | `OnlyWhitelistedCallersMayBypassQueryFilter` | `src/backend/Violet.Infrastructure.Tests/IgnoreQueryFiltersWhitelistTests.cs` |
| `/internal/*` rejects Cookie auth; `/api/v1/*` rejects `AgentService` scheme | `Cookie_On_Internal_Is_Rejected`; `AgentService_Bearer_On_ApiV1_Is_Rejected` | `src/backend/Violet.Api.Tests/Auth/SchemeScopeTests.cs` |
| `AGENT_SERVICE_TOKEN` rotation (`TokenNext` overlap) accepts both during rotation | `Primary_And_Next_Tokens_Both_Authenticate_While_Others_Fail`; `Clearing_TokenNext_Stops_Accepting_That_Value` | `src/backend/Violet.Api.Tests/Auth/SchemeScopeTests.cs` |
| Log output never contains the bearer token value | `Logging_Pipeline_Does_Not_Leak_Bearer_Token` | `src/backend/Violet.Api.Tests/Auth/LogScrubTests.cs` |

## ADR-007 — Backend API

| Rule | Test method | File |
|------|-------------|------|
| Every 4xx on `/api/v1/*` is `application/problem+json` with `traceId` | _TBD_ | _TBD_ |
| Every endpoint has OpenAPI `.Produces<T>` + `.ProducesProblem` declarations | _TBD_ | _TBD_ |
| `/internal/messages` enforces `Conversation.OwnerId == X-Acting-User-Id` | `Conversation_Owned_By_ActingUser_Returns_200`; `Conversation_Owned_By_Other_User_Returns_403` | `src/backend/Violet.Api.Tests/Auth/InternalMessagesCrossUserTests.cs` |
| `Idempotency-Key` replay returns cached response on hash match, 422 on mismatch | _TBD_ | _TBD_ |
| SSE heartbeat emitted within 15s of silence (contract test) | `SseChatContractTests` | (shared fixture) |

## ADR-008 — Frontend Components

| Rule | Test method | File |
|------|-------------|------|
| Every view passes axe-core in Playwright | _TBD_ | _TBD_ |
| Visual parity (mobile + desktop) vs `src/frontend/` prototype within 1% diff | _TBD_ | _TBD_ |
| Four headline E2E flows green | _TBD_ | _TBD_ |

## ADR-009 — Testing & Quality

| Rule | Test method | File |
|------|-------------|------|
| Zero retry-on-failure anywhere in CI | _CI grep check_ | `.github/workflows/ci-adr-compliance.yml` |
| Every `[Skip]` / `pytest.mark.skip` has an issue link | _CI scan step_ | `.github/workflows/ci-adr-compliance.yml` |
| No `DateTimeOffset.UtcNow` in Domain/Application assemblies | _Roslyn analyzer_ | `src/backend/Violet.Analyzers/ClockAnalyzer.cs` |
| This file has a row for every *Compliance & Review* bullet | _CI scan step_ | `.github/workflows/ci-adr-compliance.yml` |
