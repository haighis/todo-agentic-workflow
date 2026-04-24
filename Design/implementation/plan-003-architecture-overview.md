# Implementation Plan — ADR-003: Architecture Overview

**ADR:** [adr-003-architecture-overview.md](../adr-003-architecture-overview.md)
**Depends on plans for:** None
**Feeds into plans for:** ADR-001 (Conversational Agent), ADR-002 (Notifications & Scheduling), ADR-004 (Visual Design System), ADR-005 (Data Model), ADR-006 (Authentication & Multi-tenancy), ADR-007 (Backend API), ADR-008 (Frontend Components)

## Scope recap

This plan stands up the empty skeleton that every other ADR plan builds on: a mono-repo with a .NET 8 solution (Domain / Application / Infrastructure / Api projects), a Vue 3 + Vite + TypeScript + Pinia frontend scaffold, multi-stage Dockerfiles for both, a local `docker-compose` stack for day-to-day dev, Kubernetes manifests behind Traefik for deployment, the Prometheus / Grafana / Loki observability stack wired through OpenTelemetry, and GitHub Actions CI. No product features are implemented here — the acceptance bar is "empty app boots, is observable, and is deployable." Every stack choice in ADR-003's table is represented as a pinned dependency, a running container, or a CI step.

## Deliverables

- Mono-repo layout: `src/backend/` (.NET), `src/frontend/app/` (Vue; prototype at `src/frontend/` stays for reference), `src/agent/` (Python sidecar), `deploy/`, `.github/workflows/`, `tests/`, `docs/`
- .NET 8 solution `Violet.sln` with four csproj files: `Violet.Domain`, `Violet.Application`, `Violet.Infrastructure`, `Violet.Api`, plus a shared `Directory.Packages.props` for central package management
- Stub MediatR pipeline, EF Core `AppDbContext` against SQLite, Hangfire host registration, Swashbuckle on `/swagger`, health endpoints at `/healthz` and `/readyz`, Prometheus metrics at `/metrics`
- Vue 3 + Vite + TypeScript + Pinia + Vue Router project with `vite-plugin-pwa`, ESLint, Prettier, Vitest, and a generated OpenAPI client placeholder
- Multi-stage `Dockerfile` for the API (SDK → runtime) and the web app (Node build → nginx)
- `docker-compose.yml` for local dev: api, web, prometheus, grafana, loki, promtail, otel-collector
- Kubernetes manifests under `deploy/k8s/` (namespace, Deployment + Service for api and web, Traefik IngressRoute, ConfigMap, Secret stubs, ServiceMonitor)
- Traefik static + dynamic config with TLS placeholder and routing rules for `api.violet.local` and `app.violet.local`
- Prometheus scrape config, Grafana provisioned dashboard + datasource, Loki config, Promtail config
- OpenTelemetry wiring: `OpenTelemetry.Extensions.Hosting` in the API exporting OTLP to the collector; `@opentelemetry/sdk-web` in the frontend
- GitHub Actions: `ci-backend.yml`, `ci-frontend.yml`, `docker-publish.yml`, `codeql.yml`
- `.editorconfig`, `.gitignore`, `.gitattributes`, root `README.md` (orientation + documentation journey + run paths), `CONTRIBUTING.md`, `LICENSE`
- A single `make dev` (or equivalent `just`/PowerShell script) that brings the whole stack up locally

## Tasks

### Phase 1 — Repo foundation

- [ ] **T1** — Add root `.gitignore` (Node, .NET, Rider/VS, Docker, OS), `.gitattributes` (LF for source, CRLF for `.ps1`/`.cmd`), and `.editorconfig` (4-space C#, 2-space TS/Vue/YAML)
- [ ] **T2** — Create top-level folder skeleton: `src/{backend,frontend/app,agent}/`, `deploy/{docker,k8s,traefik,observability}/`, `.github/workflows/`, `scripts/`, `tests/`, `docs/runbooks/`
- [ ] **T3** — Add root `README.md` linking to `Design/README.md`, `docs/pitch.md`, and quick-start instructions; add `CONTRIBUTING.md` covering branch naming and commit style; add `LICENSE` (placeholder — owner to confirm)
- [x] **T3a** — Expand the root `README.md` into the primary **documentation onboarding**: a short guided tour of what lives where (`Design/`, ADRs, `docs/`, stack READMEs, `tests/README.md`, runbooks); `git clone` and prerequisites; three runnable paths with copy-paste commands — **Docker Compose** (e.g. `deploy/docker/` + dev scripts), **local command-line** (run each stack on the host without compose), and **Kind / Kubernetes** (apply `deploy/k8s/`, note any cluster/DNS prerequisites). Cross-link troubleshooting from T24 where it applies.
- [ ] **T4** — Add `scripts/dev-up-dockercompose.ps1` and `scripts/dev-up-dockercompose.sh` that call `docker compose up -d` for the full local stack, plus `scripts/dev-down-dockercompose.sh` and `scripts/dev-down-dockercompose.ps1` for teardown

### Phase 2 — .NET solution skeleton

- [ ] **T5** — Create `src/backend/Violet.sln` and `src/backend/Directory.Packages.props` enabling `ManagePackageVersionsCentrally=true`; pin versions for MediatR, EF Core 8, SQLite provider, Hangfire, Swashbuckle, OpenTelemetry, FluentValidation, Serilog
- [ ] **T6** — Add `src/backend/Violet.Domain/Violet.Domain.csproj` targeting `net8.0`, `Nullable=enable`, `TreatWarningsAsErrors=true`; include placeholder `AggregateRoot.cs` base class per ADR glossary
- [ ] **T7** — Add `src/backend/Violet.Application/Violet.Application.csproj` referencing Domain; wire MediatR and FluentValidation packages; add placeholder `ICommand`/`IQuery` marker interfaces
- [ ] **T8** — Add `src/backend/Violet.Infrastructure/Violet.Infrastructure.csproj` referencing Application; add packages for EF Core, SQLite, Hangfire; add a stub `AppDbContext : DbContext` with `OwnerId` query-filter scaffolding commented out. (No LLM SDK in .NET — the LLM integration lives in the Python agent sidecar per ADR-001; the .NET side only calls the sidecar via HTTP when a job needs agent work.)
- [ ] **T9** — Add `src/backend/Violet.Api/Violet.Api.csproj` as the `Microsoft.NET.Sdk.Web` entry point referencing Infrastructure and Application; include Swashbuckle, Serilog.AspNetCore, Hangfire.AspNetCore, OpenTelemetry.Extensions.Hosting, and `prometheus-net.AspNetCore`
- [ ] **T10** — Author `Program.cs` in `Violet.Api` that registers MediatR (scanning Application), EF Core with SQLite connection string from config, Hangfire with the same SQLite store, Swagger UI on `/swagger`, and a `MapGet("/ping")` sanity endpoint returning `{ "pong": true }`
- [ ] **T11** — Add `/healthz` (liveness) and `/readyz` (readiness — pings the DbContext) via `Microsoft.Extensions.Diagnostics.HealthChecks`
- [ ] **T12** — Add a placeholder EF Core migration (`InitialCreate`) with a single `Users` table stub so `dotnet ef database update` runs end-to-end; wire `AppDbContext.Database.Migrate()` on startup behind a config flag
- [ ] **T13** — Add `src/backend/Violet.Api.Tests/Violet.Api.Tests.csproj` using xUnit + `Microsoft.AspNetCore.Mvc.Testing`; add a smoke test that spins up a `WebApplicationFactory` and asserts `/ping` returns 200

### Phase 3 — Frontend scaffold

- [ ] **T14** — Scaffold `src/frontend/app/` with `npm create vite@latest -- --template vue-ts`; commit `package.json`, `tsconfig.json`, `vite.config.ts`; set `"type": "module"` and Node engine pin
- [ ] **T15** — Add Pinia, Vue Router 4, `@vueuse/core`, and `vite-plugin-pwa`; configure the PWA plugin in `vite.config.ts` with a minimal `manifest.webmanifest` (name, theme colour placeholder, icons stub) — offline mutations disabled per ADR
- [ ] **T16** — Add ESLint (`@vue/eslint-config-typescript` + `eslint-plugin-vue`), Prettier, and `stylelint`; wire `lint`, `format`, and `typecheck` scripts into `package.json`
- [ ] **T17** — Add Vitest + `@vue/test-utils`; add a trivial mount test for `App.vue` so the test runner is green
- [ ] **T18** — Add `src/api/` folder containing a placeholder generated client (`client.ts` that just re-exports a typed `fetch` wrapper) and a `scripts/gen-api.mjs` stub that will later run `openapi-typescript` against the backend's `/swagger/v1/swagger.json`
- [ ] **T19** — Add `src/stores/` with a placeholder `useAppStore` Pinia store and `src/views/HomeView.vue` + `src/router/index.ts` so routing compiles end-to-end

### Phase 3.5 — Python agent sidecar scaffold

- [ ] **T19a** — Create `src/agent/` folder with `pyproject.toml` (Python 3.12), adopt `uv` for dependency management, and generate an initial `uv.lock`. Add FastAPI, Uvicorn, httpx, prometheus-client, structlog as direct deps. (Detailed tool/provider/turn-loop work is owned by plan-001; this task stops at "app boots and `/health` returns 200".)
- [ ] **T19b** — Scaffold `src/agent/app/main.py` with a FastAPI app, `/health`, `/health/ready` (readiness returns 503 until config loads), and `/metrics` (prometheus-client default registry). Expose HTTP on :8080 and metrics on :9000.
- [ ] **T19c** — Add `src/agent/HARNESS.md` as a placeholder documenting: upstream project TBD (owner will fill when the specific project is chosen in plan-001), pinned commit SHA, license (must be Apache-2.0 or compatible), update procedure. Create `src/agent/vendor/.gitkeep` with a README noting this is where the vendored harness will live.
- [ ] **T19d** — Write `src/agent/Dockerfile` as a multi-stage build: `python:3.12-slim` + `uv` for `uv sync --frozen`; runtime stage is slim, non-root, `EXPOSE 8080 9000`, `ENTRYPOINT ["uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8080"]` (the top-level Python package is `app`; `pyproject.toml [tool.hatch.build.targets.wheel] packages = ["app"]`).
- [ ] **T19e** — Add `src/agent/.dockerignore`, `src/agent/tests/` with a trivial pytest that mounts the FastAPI `TestClient` and asserts `/health` returns 200, and wire `pytest` into `pyproject.toml`.

### Phase 4 — Containerization

- [ ] **T20** — Write `src/backend/Violet.Api/Dockerfile` as a multi-stage build: `mcr.microsoft.com/dotnet/sdk:8.0` for restore/publish, `mcr.microsoft.com/dotnet/aspnet:8.0` runtime, non-root user, `EXPOSE 8080`, `ENTRYPOINT ["dotnet","Violet.Api.dll"]`
- [ ] **T21** — Write `src/frontend/app/Dockerfile` as a multi-stage build: `node:20-alpine` for `npm ci && npm run build`, `nginx:1.27-alpine` runtime copying `dist/` plus an `nginx.conf` that serves SPA fallback (`try_files $uri /index.html`)
- [ ] **T22** — Add a `.dockerignore` to each image context (node_modules, bin, obj, tests, `*.md`, `.git`) to keep build context small
- [ ] **T23** — Author `deploy/docker/docker-compose.yml` with services `api` (build `src/backend/Violet.Api`), `agent` (build `src/agent/`), `web` (build `src/frontend/app`), `traefik`, `prometheus`, `grafana`, `loki`, `promtail`, `otel-collector`; wire named volumes for SQLite data, Grafana state, and Loki chunks; set `agent` env for `API_BASE_URL=http://api:8080`, `OPENROUTER_API_KEY` (from `.env`), `AGENT_SERVICE_TOKEN` (generated for local dev), and default `AGENT_CHAT_MODEL=moonshotai/kimi-k2.5`
- [ ] **T24** — Verify the compose stack end-to-end: `curl http://api.violet.local/ping` returns 200 via Traefik, `http://app.violet.local` serves the Vue app, and `curl http://agent.violet.local/health` returns 200 — add a short troubleshooting note to the root README

### Phase 5 — Observability & Traefik

- [ ] **T25** — Add `deploy/traefik/traefik.yml` (static config: entrypoints `:80`/`:443`, providers: file + docker, access log on) and `deploy/traefik/dynamic.yml` with routers: (a) `api.violet.local` `PathPrefix(/api/v1/conversations/{id:[^/]+}/messages)` → `agent:8080`, (b) `api.violet.local` fallback `PathPrefix(/)` → `api:8080` with lower priority, (c) `app.violet.local` → `web:80`; middlewares for gzip + security headers. The path-prefix split is what ADR-007's *Endpoint split* section describes.
- [ ] **T26** — Add `deploy/observability/prometheus/prometheus.yml` scraping `api:8080/metrics`, `agent:9000/metrics`, `traefik:8080/metrics`, and the otel-collector; add `deploy/observability/prometheus/rules/` directory with an empty recording-rules file
- [ ] **T27** — Add `deploy/observability/grafana/provisioning/datasources/` (Prometheus + Loki datasources) and `deploy/observability/grafana/provisioning/dashboards/` including one starter dashboard JSON (API RPS, p95 latency, error rate, Hangfire job counts)
- [ ] **T28** — Add `deploy/observability/loki/loki-config.yml` (filesystem storage, 7-day retention) and `deploy/observability/promtail/promtail-config.yml` tailing Docker container logs with labels for `service`, `level`, `trace_id`
- [ ] **T29** — Add `deploy/observability/otel-collector/config.yml` with OTLP receivers (grpc + http), `prometheus` exporter, `loki` exporter, and `logging` debug exporter; expose on ports 4317/4318
- [ ] **T30** — Wire OpenTelemetry in `Violet.Api.Program.cs`: tracing (ASP.NET Core + HttpClient + EF Core instrumentations), metrics (runtime + ASP.NET), logs via Serilog sink; exporter OTLP to `otel-collector:4317` with service name `violet-api`
- [ ] **T31** — Wire OpenTelemetry in the frontend: `@opentelemetry/sdk-web` + `@opentelemetry/instrumentation-fetch` + OTLP HTTP exporter pointed at `/otel` (Traefik-proxied to the collector); add a `VITE_OTEL_ENDPOINT` env var

### Phase 6 — Kubernetes & CI

- [ ] **T32** — Add `deploy/k8s/base/namespace.yaml` (`violet`), `deploy/k8s/base/configmap.yaml` (non-secret app config incl. `API_BASE_URL`, `AGENT_CHAT_MODEL` default), and `deploy/k8s/base/secret.example.yaml` (OpenRouter, AGENT_SERVICE_TOKEN, SendGrid, Slack, Twilio, OAuth placeholders — `.gitignore` the real one)
- [ ] **T33** — Add `deploy/k8s/base/api-deployment.yaml` + `api-service.yaml`: 1 replica, liveness `/healthz`, readiness `/readyz`, resource requests/limits, env from ConfigMap + Secret (incl. `AGENT_SERVICE_TOKEN` for validating sidecar calls to `/internal/*`), mount a PVC for SQLite at `/data`
- [ ] **T33a** — Add `deploy/k8s/base/agent-deployment.yaml` + `agent-service.yaml`: 1 replica, liveness `:8080/health`, readiness `:8080/health/ready`, metrics port `:9000`, env from ConfigMap + Secret (incl. `OPENROUTER_API_KEY`, `AGENT_SERVICE_TOKEN`, `API_BASE_URL`), small resource envelope, no persistent storage
- [ ] **T34** — Add `deploy/k8s/base/web-deployment.yaml` + `web-service.yaml`: 2 replicas, nginx readiness via `GET /`, small resource envelope
- [ ] **T35** — Add `deploy/k8s/base/traefik-ingressroute.yaml` for `api.violet.example` and `app.violet.example` with cert-manager annotations (Let's Encrypt HTTP-01 placeholder). The IngressRoute mirrors the compose split: `/api/v1/conversations/*/messages` → `agent-service`, everything else under `/api/*` and `/auth/*` → `api-service`, `/` on `app.*` → `web-service`.
- [ ] **T36** — Add `deploy/k8s/base/servicemonitor.yaml` for Prometheus Operator with two targets: one matching `app=violet-api, path=/metrics` (port 8080) and one matching `app=violet-agent, path=/metrics` (port 9000). Add `deploy/k8s/base/kustomization.yaml` indexing all of the above
- [ ] **T37** — Add `deploy/k8s/overlays/dev/` and `deploy/k8s/overlays/prod/` Kustomize overlays differing only in replica counts, image tags, and ingress hostnames
- [ ] **T38** — Add `.github/workflows/ci-backend.yml`: restore → build → test (`dotnet test`) on push and PR; cache NuGet; upload test results artifact
- [ ] **T38a** — Add `.github/workflows/ci-agent.yml`: `uv sync --frozen` → `ruff check` → `mypy` → `pytest` on push and PR; cache `~/.cache/uv`; upload pytest artifact. Also include a step that verifies `src/agent/HARNESS.md` and `src/agent/vendor/harness/` are coherent (committed SHA matches vendored tree).
- [ ] **T39** — Add `.github/workflows/ci-frontend.yml`: `npm ci` → `npm run lint` → `npm run typecheck` → `npm run test` → `npm run build`; cache `~/.npm`
- [ ] **T40** — Add `.github/workflows/docker-publish.yml`: on push to `main` and tagged releases, build + push `ghcr.io/<org>/violet-api`, `ghcr.io/<org>/violet-agent`, and `ghcr.io/<org>/violet-web` using `docker/build-push-action` with OCI labels and SBOM
- [ ] **T41** — Add `.github/workflows/codeql.yml` scanning C#, JavaScript/TypeScript, **and Python** on a weekly schedule and on PRs
- [ ] **T42** — Add a `renovate.json` (or Dependabot `.github/dependabot.yml`) covering NuGet, npm, **pip / uv**, GitHub Actions, and Dockerfile base images on a weekly cadence

## Done when

- [ ] All tasks above complete
- [ ] ADR-003's Compliance & Review rules hold: no new top-level dependency has been introduced beyond the stack table; no Out-of-scope behaviour is implemented; glossary terms are used as written wherever they appear in code comments or folder names
- [ ] `dotnet build src/backend/Violet.sln` is clean with warnings-as-errors
- [ ] `dotnet test src/backend/Violet.sln` passes the API smoke test
- [ ] `docker compose -f deploy/docker/docker-compose.yml up -d` brings the full local stack up; `curl http://api.violet.local/ping` returns 200 (routed to `api`), `curl http://api.violet.local/api/v1/conversations/deadbeef/messages` reaches the `agent` pod (404s from FastAPI, but proves routing), and `http://app.violet.local` serves the Vue app
- [ ] `/metrics` on both `api` (`:8080`) and `agent` (`:9000`) is scraped by Prometheus (both visible in the Prometheus `targets` page as UP)
- [ ] The starter Grafana dashboard shows non-zero request count after hitting `/ping` a few times
- [ ] Loki shows structured logs from the API container via Promtail
- [ ] OpenTelemetry traces for a `/ping` request appear end-to-end (frontend fetch → Traefik → API → EF Core) in the collector's debug logs
- [ ] `kubectl apply -k deploy/k8s/overlays/dev` deploys cleanly to a local `kind`/`minikube` cluster and the same two hostnames resolve
- [ ] All four GitHub Actions workflows are green on `main`
