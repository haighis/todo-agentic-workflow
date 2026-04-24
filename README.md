# Violet

A personal task manager you *talk with*, not one you operate. Capture in natural language, get proactive help, reach through whatever channel you actually check.


## Product Video

[Violet — a personal task manager that talks with you](https://app.heygen.com/videos/violet-a-personal-task-manager-that-talks-with-you-c61e181a050645b783f4fc5e22440725).

## Home screen

![Violet home screen](HomeScreenshot.png)

---

## Documentation map — where to read first / Explanation Notes

Use this table as an **onboarding path**; each row is the next layer of detail.

| Step | Topic | Location |
|:---:|:---|:---|
| 1 | Vision and product framing | [`Design/pitch.md`](Design/pitch.md) |
| 2 | MVP / Later features and success criteria | [`Design/features.md`](Design/features.md) |
| 3 | Architecture decisions (numbered ADRs + index) | [`Design/README.md`](Design/README.md) |
| 4 | Sprint execution order across plans | [`Design/implementation/sprint-backlog.md`](Design/implementation/sprint-backlog.md) |
| 5 | Per-topic implementation plans (`plan-NNN-*.md`) | [`Design/implementation/`](Design/implementation/) |
| 6 | Operational / contract artefacts (SSE schemas, parity notes) | [`docs/`](docs/) |
| 7 | Cross-stack testing tiers, how to run, flake policy | [§ Testing](#testing) below · [`tests/README.md`](tests/README.md) · [`tests/invariants.md`](tests/invariants.md) |

**`docs/` highlights**

| Doc | Purpose |
|:---|:---|
| [`docs/sse-chat-contract.md`](docs/sse-chat-contract.md) | SSE event shapes for chat streaming |
| [`docs/schemas/sse-events/`](docs/schemas/sse-events/) | JSON schemas per SSE event type |
| [`docs/parity-walkthrough.md`](docs/parity-walkthrough.md) | Visual parity checks |
| [`docs/lighthouse-baseline.md`](docs/lighthouse-baseline.md) | Lighthouse baseline notes |
| [`docs/runbooks/rotate-agent-service-token.md`](docs/runbooks/rotate-agent-service-token.md) | Rotating `AGENT_SERVICE_TOKEN` |

**Stack-specific READMEs**

| Stack | README |
|:---|:---|
| API host | [`src/backend/Violet.Api/README.md`](src/backend/Violet.Api/README.md) |
| Persistence | [`src/backend/Violet.Infrastructure/Persistence/README.md`](src/backend/Violet.Infrastructure/Persistence/README.md) |
| Auth configuration | [`src/backend/Violet.Api/Auth/README.md`](src/backend/Violet.Api/Auth/README.md) |
| Frontend (Vue) | [`src/frontend/app/README.md`](src/frontend/app/README.md) |

---

## Repo layout (short)

| Path | Contents |
|:---|:---|
| [`Design/`](Design/) | ADRs, implementation plans, sprint backlog |
| [`docs/`](docs/) | Contracts, baselines, runbooks (see above) |
| [`src/frontend/`](src/frontend/) | Static prototype (reference); production app is [`src/frontend/app/`](src/frontend/app/) |
| [`src/backend/`](src/backend/) | .NET 8 (`net8.0`) — Domain, Application, Infrastructure, Api + tests; [`global.json`](global.json) SDK policy for `dotnet` / CI |
| [`src/agent/`](src/agent/) | Python 3.12 agent sidecar (FastAPI, chat SSE, tools) |
| [`deploy/docker/`](deploy/docker/) | `docker-compose.yml` for local full stack |
| [`deploy/k8s/`](deploy/k8s/) | Kustomize base + `dev` / `prod` overlays |
| [`deploy/traefik/`](deploy/traefik/) · [`deploy/observability/`](deploy/observability/) | Edge proxy and observability configs consumed by Compose |
| [`scripts/`](scripts/) | `dev-up-dockercompose` / `dev-down-dockercompose` (Compose), `dev-stack-*` (local), `gen-swagger`, `rotate-agent-token` |
| [`.github/workflows/`](.github/workflows/) | CI per stack |

---

## Prerequisites

| Tool | Notes |
|:---|:---|
| **Git** | Any recent version |
| **.NET SDK** | Backend targets **.NET 8** (`net8.0`). Use the SDK policy in [`global.json`](global.json) for local and CI `dotnet` commands. Container builds use `sdk:8.0` / `aspnet:8.0` in [`Violet.Api/Dockerfile`](src/backend/Violet.Api/Dockerfile). |
| **Node.js ≥ 20** | Frontend (`src/frontend/app`) |
| **Python 3.12** + **[uv](https://github.com/astral-sh/uv)** | Agent (`src/agent`) |
| **Docker Desktop** (or Docker Engine + Compose plugin) | Compose and Kubernetes image workflows |

Optional: **kubectl**, **kind** (or another cluster), **Traefik** and **cert-manager** CRDs on-cluster for the Kubernetes path.

---

## Clone the repository

```bash
git clone https://github.com/haighis/todo-agentic-workflow.git
cd todo-agentic-workflow
```

Use your fork or upstream URL as appropriate.

---

## Setup Steps / Run the stack

Pick **one** path below. Compose gives you Traefik routing and observability; local CLIs are lighter for single-stack work; Kubernetes matches production-shaped deploys.

### A — Docker Compose (full local stack)

**1. URLs (default).** The stack is reachable on fixed localhost ports; no hosts file is required. Override `VIOLET_APP_PORT` / `VIOLET_API_PORT` / `VIOLET_AGENT_PORT` in `deploy/docker/.env` if they clash with other tools.

**2. Optional — pretty hostnames on port 80.** If you use Traefik on `${TRAFEFIK_HTTP_PORT:-80}` and want `*.violet.local` names, add to your hosts file (`C:\Windows\System32\drivers\etc\hosts` on Windows, `/etc/hosts` on Linux/macOS):

```text
127.0.0.1 api.violet.local app.violet.local
```

**3. Environment.** For real chat turns, set `OPENROUTER_API_KEY` in your shell or a `.env` file in the repo root — Compose substitutes it into the `agent` service (see [`deploy/docker/docker-compose.yml`](deploy/docker/docker-compose.yml)). `AGENT_SERVICE_TOKEN` defaults for local dev via Compose; override if you need a specific token.

**4. Start**

```bash
# Unix / Git Bash / WSL
./scripts/dev-up-dockercompose.sh

# Windows PowerShell
./scripts/dev-up-dockercompose.ps1
```

Equivalent manual invocation from the repo root:

```bash
docker compose -f deploy/docker/docker-compose.yml up -d
```

**5. Useful URLs**

| Service | URL |
|:---|:---|
| Web app | http://localhost:18080 |
| API (via Traefik) | http://localhost:18081 |
| Swagger UI | http://localhost:18081/swagger |
| Agent health | http://localhost:18082/health |
| Traefik dashboard | http://localhost:8081 |
| Grafana | http://localhost:3001 |
| Prometheus | http://localhost:9090 |

Optional: same stack on hostnames (requires hosts + Traefik on port 80): `http://app.violet.local`, `http://api.violet.local` (Swagger at `/swagger` on the API host).

**6. Logs and teardown**

```bash
docker compose -f deploy/docker/docker-compose.yml logs -f
./scripts/dev-down-dockercompose.sh   # Unix / Git Bash / WSL
./scripts/dev-down-dockercompose.ps1  # PowerShell
```

**Troubleshooting (Compose)**

- **`connection refused` on `http://localhost:18080` / `18081`:** Confirm containers are healthy (`docker compose … ps`) and that host ports 18080, 18081, 18082, 80 (if used), and 8081 are not taken by other apps.
- **`connection refused` on `*.violet.local` (optional hostname flow):** Confirm hosts-file entries and the same health checks.
- **Agent or API loops / unhealthy:** Check `docker compose … logs api agent traefik`.
- **Chat fails with LLM errors:** Export `OPENROUTER_API_KEY` and recreate the stack.

---

### B — Local command line (without Docker)

Use three terminals from the repo root. Ports: API **5080**, Vite **5173**, agent **8080** (defaults below).

**Terminal 1 — API**

```bash
dotnet restore src/backend/Violet.sln
dotnet run --project src/backend/Violet.Api
```

Uses `applicationUrl` from [`launchSettings.json`](src/backend/Violet.Api/Properties/launchSettings.json): `http://localhost:5080`.

**Terminal 2 — Frontend**

```bash
cd src/frontend/app
npm ci
npm run dev
```

Vite serves on **5173** and proxies `/api`, `/auth`, `/signin-*`, `/internal` to `http://localhost:5080` ([`vite.config.ts`](src/frontend/app/vite.config.ts)).

**Terminal 3 — Agent**

```bash
cd src/agent
uv sync
# Point the agent at your local API (Compose uses http://api:8080 internally).
set API_BASE_URL=http://localhost:5080          # Windows cmd
# $env:API_BASE_URL='http://localhost:5080'     # PowerShell
# export API_BASE_URL=http://localhost:5080     # bash
uv run uvicorn app.main:app --reload --host 127.0.0.1 --port 8080
```

Set `OPENROUTER_API_KEY` (and any other vars from [`src/agent/app/config.py`](src/agent/app/config.py)) in the same shell if you want live model calls.

**Chat / SSE:** The browser posts to the agent’s **`/api/v1/conversations/{id}/messages`** route. The default `VITE_AGENT_BASE_URL` is `/api/v1`, which assumes the same origin as the SPA — under plain Vite dev, route chat to the agent explicitly:

```bash
# Unix / PowerShell — run before `npm run dev`
export VITE_AGENT_BASE_URL=http://127.0.0.1:8080/api/v1
```

Then open **http://localhost:5173**.

OAuth and cookies are easiest to exercise through **Compose** (`http://localhost:18080` + the API on `http://localhost:18081`, or the optional `*.violet.local` + port 80 flow) or a production-like ingress; CLI mode is aimed at API/UI/agent development with less infrastructure.

---

### C — Kubernetes (including kind)

Manifests live under [`deploy/k8s/`](deploy/k8s/): **`base`** plus **`overlays/dev`** and **`overlays/prod`**. They assume **Traefik** `IngressRoute` CRDs and **cert-manager** (see comments in [`deploy/k8s/base/traefik-ingressroute.yaml`](deploy/k8s/base/traefik-ingressroute.yaml)).

**Typical flow**

1. Create a cluster (example with [kind](https://kind.sigs.k8s.io/)):

   ```bash
   kind create cluster --name violet
   ```

2. Install cluster dependencies you do not already have (Traefik, cert-manager, a `ClusterIssuer` such as `letsencrypt-http01` — names must match the manifests).

3. **Images:** Overlays reference `ghcr.io/violet/api`, `ghcr.io/violet/agent`, `ghcr.io/violet/web` with tags such as `dev-latest` ([`deploy/k8s/overlays/dev/kustomization.yaml`](deploy/k8s/overlays/dev/kustomization.yaml)). Build from this repo, push to a registry your cluster can pull, **or** `kind load docker-image …` after local `docker build`.

4. **Secrets:** Never commit real secrets. Start from [`deploy/k8s/base/secret.example.yaml`](deploy/k8s/base/secret.example.yaml); create a `Secret` named `violet-secrets` in namespace `violet` (copy the shape, use `kubectl create secret …`, or use sealed secrets / external secrets in real environments).

5. **Apply:**

   ```bash
   kubectl apply -k deploy/k8s/overlays/dev
   ```

6. **DNS / hosts:** Dev overlay routes use hostnames such as **`api.violet.local`** and **`app.violet.local`** — point them at your ingress/load balancer IP (or add `/etc/hosts` entries when using a local cluster port-forward).

For token rotation procedures after deploy, see [`docs/runbooks/rotate-agent-service-token.md`](docs/runbooks/rotate-agent-service-token.md).

---

## Testing

Normative policy and budgets: [`Design/adr-009-testing-and-quality.md`](Design/adr-009-testing-and-quality.md). Day-to-day cheat sheet: [`tests/README.md`](tests/README.md). ADR compliance ↔ named tests: [`tests/invariants.md`](tests/invariants.md).

### What the tiers mean

| Tier | Proves | Typical tools |
|:---|:---|:---|
| **Unit** | A pure function, value object, or one class in isolation | xUnit (.NET), pytest (agent), Vitest (Vue) |
| **Integration** | Several types wired (DI, `WebApplicationFactory`, `TestClient`, real `DbContext`, or MSW in the browser) | xUnit, pytest, Vitest + MSW |
| **Contract** | A producer’s published contract (e.g. SSE events, schema) is honored on both sides | Shared fixtures, [`docs/schemas/`](docs/schemas/) where applicable |
| **E2E** | A user-visible flow in a real browser | Playwright (`src/frontend/app/tests/e2e/`) |

### Where tests live (by stack)

| Stack | Code locations |
|:---|:---|
| .NET | `src/backend/Violet.Api.Tests/`, `src/backend/Violet.Infrastructure.Tests/` (solution: `src/backend/Violet.sln`) |
| Python agent | `src/agent/tests/` (pytest) |
| Vue app | `src/frontend/app/src/**/*.{test,spec}.ts`, `src/frontend/app/tests/compliance/**/*.test.ts` (Vitest), and `src/frontend/app/tests/e2e/*.spec.ts` (Playwright) |

### How to run them locally

From the **repository root** unless noted.

**Backend (xUnit)** — runs all test projects in the solution:

```bash
dotnet test src/backend/Violet.sln
```

**Agent (pytest)**:

```bash
cd src/agent
uv sync
uv run pytest
```

**Frontend — unit/component (Vitest)**:

```bash
cd src/frontend/app
npm ci
npm run test
```

**Frontend — E2E (Playwright)** — builds, then either serves `vite preview` on `127.0.0.1:4173` (default) or, with the stack up, the full app on Traefik (see `playwright.config.ts` and `E2E_FULL_STACK`):

```bash
cd src/frontend/app
npx playwright install   # first time, install browsers
npm run test:e2e         # `build` + `playwright test` (or `npx playwright test` after a build)
```

**CI** mirrors the same commands: [`.github/workflows/ci-backend.yml`](.github/workflows/ci-backend.yml), [ci-agent.yml](.github/workflows/ci-agent.yml), [ci-frontend.yml](.github/workflows/ci-frontend.yml) (Playwright E2E runs in the frontend workflow after a Chromium install).

---
