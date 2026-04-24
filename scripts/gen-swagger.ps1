#!/usr/bin/env pwsh
# Plan-007 T17 Sprint-3 workaround. Emits $repo/artifacts/swagger.json from
# the compiled Violet.Api.dll using the locally-installed
# Swashbuckle.AspNetCore.Cli tool. Build must succeed first.
#
# Usage: pwsh ./scripts/gen-swagger.ps1

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$apiCsproj = Join-Path $root 'src/backend/Violet.Api/Violet.Api.csproj'
$apiDll = Join-Path $root 'src/backend/Violet.Api/bin/Debug/net8.0/Violet.Api.dll'
$artifacts = Join-Path $root 'artifacts'
$outputPath = Join-Path $artifacts 'swagger.json'

Write-Host "Building $apiCsproj ..."
dotnet build $apiCsproj --nologo | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed" }

if (-not (Test-Path $artifacts)) {
    New-Item -ItemType Directory -Path $artifacts | Out-Null
}

Write-Host "Restoring dotnet tools ..."
dotnet tool restore | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dotnet tool restore failed" }

Write-Host "Generating $outputPath ..."
dotnet swagger tofile --output $outputPath $apiDll v1
if ($LASTEXITCODE -ne 0) { throw "swagger tofile failed" }

Write-Host "OK: $outputPath"
