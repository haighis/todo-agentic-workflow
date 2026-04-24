$ErrorActionPreference = 'Stop'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ComposeFile = Join-Path $RepoRoot 'deploy/docker/docker-compose.yml'

if (-not (Test-Path $ComposeFile)) {
  Write-Host "No compose file at $ComposeFile; nothing to do."
  exit 0
}

Push-Location $RepoRoot
try {
  docker compose -f $ComposeFile down
}
finally {
  Pop-Location
}
