#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if ! command -v dotnet >/dev/null 2>&1; then
  exec nix develop "${root}" -c "${BASH_SOURCE[0]}" "$@"
fi

"${root}/scripts/fetch-bepinex.sh"
dotnet build "${root}/src/NineSolsAssist/NineSolsAssist.csproj" -c Release
dotnet build "${root}/src/NineSolsAssist.Runtime/NineSolsAssist.Runtime.csproj" -c Release
dotnet build "${root}/src/NineSolsAssist.Patcher/NineSolsAssist.Patcher.csproj" -c Release
