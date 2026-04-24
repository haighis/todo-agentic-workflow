#!/usr/bin/env bash
# Stop the local stack.
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
COMPOSE_FILE="$REPO_ROOT/deploy/docker/docker-compose.yml"

if [[ ! -f "$COMPOSE_FILE" ]]; then
  echo "No compose file at $COMPOSE_FILE; nothing to do." >&2
  exit 0
fi

cd "$REPO_ROOT"
docker compose -f "$COMPOSE_FILE" down
