<#
.SYNOPSIS
  Boot the full local stack via docker-compose.
.DESCRIPTION
  Windows PowerShell counterpart of dev-up-dockercompose.sh. Stop with scripts/dev-down-dockercompose.ps1.
#>

$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ComposeFile = Join-Path $RepoRoot 'deploy/docker/docker-compose.yml'

if (-not (Test-Path $ComposeFile)) {
  Write-Host "note: $ComposeFile does not exist yet (Sprint 1 adds it)." -ForegroundColor Yellow
  Write-Host "      For now, run each stack individually:"
  Write-Host "        dotnet run --project src/backend/Violet.Api"
  Write-Host "        cd src/frontend/app; npm run dev"
  Write-Host "        cd src/agent; uv run uvicorn app.main:app --reload"
  exit 1
}

Push-Location $RepoRoot
try {
  docker compose -f $ComposeFile up -d
  Write-Host ""
  Write-Host "Stack starting. Tail logs with:   docker compose -f $ComposeFile logs -f"
  Write-Host "Traefik dashboard:                http://localhost:8081"
  Write-Host "App:                              http://localhost:18080"
  Write-Host "API:                              http://localhost:18081"
  Write-Host "Swagger:                          http://localhost:18081/swagger"
  Write-Host "Agent health:                     http://localhost:18082/health"
  Write-Host "Grafana:                          http://localhost:3001"
}
finally {
  Pop-Location
}
