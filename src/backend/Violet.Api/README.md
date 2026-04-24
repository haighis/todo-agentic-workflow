# Violet.Api

ASP.NET Core 8 Minimal-API host (`net8.0`). The repository root [`global.json`](../../../global.json) is what `dotnet` and CI use for the SDK. Composition root for `/auth/*`,
`/api/v1/*` (future Phase 4–6), `/internal/*`, and operational routes.

## Sprint-3 Swagger generation (plan-007 T17 deferral)

The plan calls for a post-build target that runs
`dotnet swagger tofile` after every build. Swashbuckle's CLI fully boots
the web host (which triggers migrations, env-var validation, and OTel
collector dialouts) before it can emit `swagger.json`, so wiring it
inside `Violet.Api.csproj` as a `<Target AfterTargets="Build">` reliably
fails the build in environments that aren't fully configured — exactly
the scenarios where a build should succeed (clean checkouts, CI agents
without a populated user-secrets store, etc.).

The plan allows for this exact deferral:

> If you can't get the post-build target to work cleanly, add a manual
> `scripts/gen-swagger.ps1` + `.sh` that runs the tool and document it in
> the API README as the Sprint-3 workaround; file a note for a follow-up.

**Workaround:** run one of

```
pwsh ./scripts/gen-swagger.ps1        # cross-platform
./scripts/gen-swagger.sh              # bash
```

Both scripts:

1. `dotnet build Violet.Api.csproj`
2. `dotnet tool restore` (installs `Swashbuckle.AspNetCore.Cli` per
   `.config/dotnet-tools.json`)
3. `dotnet swagger tofile --output artifacts/swagger.json
   src/backend/Violet.Api/bin/Debug/net8.0/Violet.Api.dll v1`

Running the scripts requires either a populated dev environment or the
relevant env vars set (`ConnectionStrings__AppDb`,
`Auth__AgentService__Token`). The follow-up task is to either
extract Swashbuckle's document builder into a dedicated CLI entry point
that bypasses the full host, or switch to `Microsoft.AspNetCore.OpenApi`
whose source generator does not need to start the host.

## Endpoint groups

- `MapAuthEndpoints` — OAuth challenge, logout, `/auth/me`,
  `/api/v1/auth/whoami`, `/auth/complete-profile` (plan-006).
- `MapInternalEndpoints` — sidecar-only `/internal/*` surface
  (plan-007 Phase 5.5).
- `MapOperationalEndpoints` — canonical aliases `/health` → `/healthz`,
  `/health/ready` → `/readyz` (plan-007 T18).
- `MapEndpoints` aggregator (plan-007 T1) chains all of the above;
  Phase 4–6 aggregate groups plug into the same aggregator.
