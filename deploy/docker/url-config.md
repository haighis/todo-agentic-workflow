# URL config — Docker Compose stack

Quick reference for the [docker-compose.yml](docker-compose.yml) dev stack. Copy [`.env.example`](.env.example) to **`.env`** to override ports and secrets.

## Default (no hosts file)

Traefik serves dedicated **localhost** ports. Override with `VIOLET_APP_PORT`, `VIOLET_API_PORT`, and `VIOLET_AGENT_PORT` in **`.env`**; keep the same `VIOLET_APP_PORT` value the API’s `Cors__SpaOrigin` line picks up in Compose (see [docker-compose.yml](docker-compose.yml)).

| Service | Base URL (defaults) | Notes |
|:--------|:--------------------|:------|
| Web (Vue) | `http://localhost:18080` | Traefik `violet-app` entrypoint. |
| API | `http://localhost:18081` | Traefik `violet-api` — same path split as the optional hostname flow. |
| Swagger UI | `http://localhost:18081/swagger` | Swashbuckle; OpenAPI JSON at `/swagger/v1/swagger.json`. |
| Agent (chat `POST` SSE) | `http://localhost:18081` + `/api/v1/conversations/{id}/messages` | Traefik routes to `agent` (priority over API). |
| Agent `/health` | `http://localhost:18082/health` | `ports:` on the `agent` service (bypasses Traefik). |
| OTLP HTTP (browser) | `http://localhost:18080/otel/...` | Matched on the app entrypoint; stripped and forwarded to the collector. |

| UI | URL | Notes |
|:---|:----|:------|
| Traefik dashboard | `http://localhost:8081` | Default **8081** (`TRAFEFIK_DASHBOARD_PORT`). |

## Optional: hostnames on Traefik :80

If you use the legacy **`web`** entrypoint (`TRAFEFIK_HTTP_PORT`, default `80`) and want `*.violet.local` names, point them at the Docker host:

```text
127.0.0.1 app.violet.local api.violet.local
```

If `TRAFEFIK_HTTP_PORT` is not `80`, include that port on every `http://*.violet.local` URL.

## Port overrides (`.env`)

| Variable | Default in Compose | Affects |
|:---------|:-------------------|:--------|
| `VIOLET_APP_PORT` | `18080` | Web + OTLP route on the host. |
| `VIOLET_API_PORT` | `18081` | API + agent chat on the host. |
| `VIOLET_AGENT_PORT` | `18082` | Agent only — published for `/health` and other agent routes. |
| `TRAFEFIK_HTTP_PORT` | `80` | Optional **web** entrypoint: Traefik `Host` rules for `app.violet.local` / `api.violet.local`. |
| `TRAFEFIK_DASHBOARD_PORT` | `8081` | Traefik **dashboard** on the host. |
| `GRAFANA_HOST_PORT` | `3001` | Host port mapped to Grafana’s in-container `3000`. |

## Direct host ports (bypass some Traefik use)

| Service | URL | Host port in Compose |
|:--------|:----|:------------------------|
| Grafana | `http://localhost:{GRAFANA_HOST_PORT}` | Default **3001** |
| Prometheus | `http://localhost:9090` | **9090** |
| Loki | `http://localhost:3100` | **3100** |
| OTel Collector (gRPC) | `localhost:4317` | **4317** |
| OTel Collector (HTTP) | `http://localhost:4318` | **4318** |

- In-cluster: `http://agent:8080/health` (and `api:8080` for the .NET service).

---

*Project-wide URLs (local CLI, Kubernetes) live in [docs/url-config.md](../../docs/url-config.md).*
