# URL config — Violet

This page lists how to reach the app, API, agent, and observability tools in each environment. **Docker Compose** is detailed in the dedicated card: [deploy/docker/url-config.md](../deploy/docker/url-config.md).

## Docker Compose (full stack)

Use the **[Docker URL config card](../deploy/docker/url-config.md)** for hosts file, `deploy/docker/.env` port variables, and tables for:

- Default: `http://localhost:18080` (web), `http://localhost:18081` (API + Swagger at `/swagger`), and optional `*.violet.local` on Traefik port 80 (see card); also Traefik dashboard, Grafana, Prometheus, Loki, OpenTelemetry.

Bring up: `docker compose -f deploy/docker/docker-compose.yml up -d` (or `./scripts/dev-up-dockercompose.sh` / `./scripts/dev-up-dockercompose.ps1` from the repo root).

## Local development (no Docker)

Three processes; ports follow [root README.md](../README.md#b--local-command-line-without-docker).

| Layer | URL |
|:------|:----|
| .NET API | `http://localhost:5080` |
| Vite (SPA) | `http://localhost:5173` |
| Python agent (FastAPI) | `http://127.0.0.1:8080` (e.g. `/health`) |

To route chat to the local agent, set `VITE_AGENT_BASE_URL` as described in the README (Compose uses the same host for API; plain Vite often points the agent at `http://127.0.0.1:8080/api/v1`).

## Kubernetes

Manifests under [deploy/k8s/](../deploy/k8s/). The dev overlay still uses hostnames like **`app.violet.local`** and **`api.violet.local`**, but they must resolve to your **cluster ingress** or the address you get from `kubectl` / port-forward, not automatic `127.0.0.1` on port 80 unless you wire that yourself.

## Related docs

| Doc | Purpose |
|:----|:--------|
| [deploy/docker/url-config.md](../deploy/docker/url-config.md) | Compose URL card and port overrides |
| [README — Run the stack](../README.md#run-the-stack) | Compose vs CLI vs k8s overview |
