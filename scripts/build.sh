#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

if ! command -v dotnet >/dev/null 2>&1; then
  exec nix develop "${root}" -c "${BASH_SOURCE[0]}" "$@"
fi

# Resolve the game's Managed dir per OS so the build can reference the game DLLs.
# The csproj files default to the macOS path; override it on Linux (Proton/Windows build).
case "$(uname -s)" in
  Linux)
    game_managed="${GAME_MANAGED_DIR:-${HOME}/.local/share/Steam/steamapps/common/Nine Sols/NineSols_Data/Managed}"
    ;;
  *)
    # macOS default lives in the csproj; only override if explicitly provided.
    game_managed="${GAME_MANAGED_DIR:-}"
    ;;
esac

build_args=(-c Release)
if [[ -n "${game_managed}" ]]; then
  build_args+=("-p:GameManagedDir=${game_managed}")
fi

"${root}/scripts/fetch-bepinex.sh"
dotnet build "${root}/src/NineSolsAssist/NineSolsAssist.csproj" "${build_args[@]}"
dotnet build "${root}/src/NineSolsAssist.Runtime/NineSolsAssist.Runtime.csproj" "${build_args[@]}"
dotnet build "${root}/src/NineSolsAssist.Patcher/NineSolsAssist.Patcher.csproj" "${build_args[@]}"
