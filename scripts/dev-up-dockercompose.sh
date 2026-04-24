#!/usr/bin/env bash
# Boot the full local stack via docker-compose.
# Stop with scripts/dev-down-dockercompose.sh.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
COMPOSE_FILE="$REPO_ROOT/deploy/docker/docker-compose.yml"

if [[ ! -f "$COMPOSE_FILE" ]]; then
  echo "note: $COMPOSE_FILE does not exist yet (Sprint 1 adds it)." >&2
  echo "      For now, run each stack individually:" >&2
  echo "        dotnet run --project src/backend/Violet.Api" >&2
  echo "        cd src/frontend/app && npm run dev" >&2
  echo "        cd src/agent && uv run uvicorn app.main:app --reload" >&2
  exit 1
fi

cd "$REPO_ROOT"
docker compose -f "$COMPOSE_FILE" up -d
echo ""
echo "Stack starting. Tail logs with:   docker compose -f $COMPOSE_FILE logs -f"
echo "Traefik dashboard:                http://localhost:8081"
echo "App:                              http://localhost:18080"
echo "API:                              http://localhost:18081"
echo "Swagger:                          http://localhost:18081/swagger"
echo "Agent health:                     http://localhost:18082/health"
echo "Grafana:                          http://localhost:3001"
