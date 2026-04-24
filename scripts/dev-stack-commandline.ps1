<#!
  Starts the three local dev processes in separate windows:
    1. .NET API       - http://localhost:5080  (Vite proxies /api, /auth, … here)
    2. Python agent   - http://127.0.0.1:8090 (Vite proxies chat SSE POST here; see vite-dev-agent-proxy.ts)
    3. Vite SPA       - http://localhost:5173

  Secrets: create `deploy/local/.env` (gitignored). See `deploy/local/env.example`.
  Override agent port: `$env:VIOLET_AGENT_PORT = '8091'` before running this script.

  After running, open the SPA and sign in (OAuth) so the agent receives `.AspNetCore.Cookies`;
  API dev-bypass alone does not mint a cookie for the agent.
#>

#Requires -Version 5.1
param(
    [string] $RepoRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dev-stack-import-env.ps1')

$envDir = Join-Path $RepoRoot 'deploy/local'
$envFile = Join-Path $envDir '.env'
if (-not (Test-Path -LiteralPath $envDir)) {
    New-Item -ItemType Directory -Path $envDir | Out-Null
}

Import-DevStackEnvToProcess $envFile

if (-not $env:OPENROUTER_API_KEY) {
    Write-Warning 'OPENROUTER_API_KEY is not set. Add deploy/local/.env or set the variable in this shell.'
}

if (-not $env:AGENT_SERVICE_TOKEN) {
    [Environment]::SetEnvironmentVariable(
        'AGENT_SERVICE_TOKEN',
        'dev-token-not-for-prod-at-least-32-chars-long',
        'Process'
    )
}

[Environment]::SetEnvironmentVariable('API_BASE_URL', 'http://127.0.0.1:5080', 'Process')

$apiDir = Join-Path $RepoRoot 'src/backend/Violet.Api'
$agentDir = Join-Path $RepoRoot 'src/agent'
$feDir = Join-Path $RepoRoot 'src/frontend/app'

foreach ($p in @($apiDir, $agentDir, $feDir)) {
    if (-not (Test-Path -LiteralPath $p)) {
        throw "Missing path: $p"
    }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet is not on PATH. Install the .NET SDK, then re-open the terminal and try again.'
}
if (-not (Get-Command uv -ErrorAction SilentlyContinue)) {
    throw 'uv is not on PATH. Install from https://docs.astral.sh/uv/ and re-open the terminal, or add uv to your user PATH.'
}
if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw 'npm is not on PATH. Install Node.js (LTS) and try again.'
}

if (-not (Test-Path -LiteralPath (Join-Path $feDir 'node_modules/vite'))) {
    Write-Host 'Installing frontend dependencies (npm ci)...'
    Push-Location $feDir
    npm ci
    Pop-Location
}

$pwshExe = if (Get-Command pwsh -ErrorAction SilentlyContinue) {
    (Get-Command pwsh).Source
} elseif (Get-Command powershell.exe -ErrorAction SilentlyContinue) {
    (Get-Command powershell.exe).Source
} else {
    throw 'Neither pwsh nor powershell.exe found on PATH.'
}

$apiScript = Join-Path $PSScriptRoot 'dev-stack-api.ps1'
$agentScript = Join-Path $PSScriptRoot 'dev-stack-agent.ps1'
$feScript = Join-Path $PSScriptRoot 'dev-stack-frontend.ps1'
foreach ($s in @($apiScript, $agentScript, $feScript)) {
    if (-not (Test-Path -LiteralPath $s)) {
        throw "Missing script: $s"
    }
}

Write-Host 'Starting API on :5080...'
Start-Process -FilePath $pwshExe -ArgumentList @(
    '-NoExit',
    '-NoLogo',
    '-File', $apiScript
)

Start-Sleep -Seconds 2

Write-Host "Starting agent (uvicorn) on $(
    if ($env:VIOLET_AGENT_PORT) { $env:VIOLET_AGENT_PORT } else { '8090' }
)..."
Start-Process -FilePath $pwshExe -ArgumentList @(
    '-NoExit',
    '-NoLogo',
    '-File', $agentScript,
    '-RepoRoot', $RepoRoot
)

Start-Sleep -Seconds 1

Write-Host 'Starting Vite on :5173...'
Start-Process -FilePath $pwshExe -ArgumentList @(
    '-NoExit',
    '-NoLogo',
    '-File', $feScript
)

Write-Host ''
Write-Host 'Done. Open http://localhost:5173 - sign in with Google via Auth0 for chat (session cookie).'
Write-Host 'API: http://localhost:5080   Agent: http://127.0.0.1:8090'
