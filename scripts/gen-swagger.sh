#!/usr/bin/env bash
# Plan-007 T17 Sprint-3 workaround. Emits $repo/artifacts/swagger.json from
# the compiled Violet.Api.dll using the locally-installed
# Swashbuckle.AspNetCore.Cli tool. Build must succeed first.
#
# Usage: ./scripts/gen-swagger.sh

set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
api_csproj="${root}/src/backend/Violet.Api/Violet.Api.csproj"
api_dll="${root}/src/backend/Violet.Api/bin/Debug/net8.0/Violet.Api.dll"
artifacts="${root}/artifacts"
output_path="${artifacts}/swagger.json"

echo "Building ${api_csproj} ..."
dotnet build "${api_csproj}" --nologo >/dev/null

mkdir -p "${artifacts}"

echo "Restoring dotnet tools ..."
dotnet tool restore >/dev/null

echo "Generating ${output_path} ..."
dotnet swagger tofile --output "${output_path}" "${api_dll}" v1

echo "OK: ${output_path}"
