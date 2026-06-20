#!/usr/bin/env bash
set -euo pipefail

if [[ "$(uname -s)" == "Linux" ]]; then
  # Under Proton, BepInEx loads via the game's Steam launch options
  # (WINEDLLOVERRIDES="winhttp=n,b" %command%), so launch through Steam.
  if ! command -v steam >/dev/null 2>&1; then
    echo "steam not found on PATH. Launch Nine Sols from the Steam UI instead." >&2
    exit 1
  fi
  exec steam -applaunch 1809540 "$@"
fi

game_dir="${GAME_DIR:-${HOME}/Library/Application Support/Steam/steamapps/common/Nine Sols}"
app_name="${APP_NAME:-NineSols.app}"

export SteamAppId="${SteamAppId:-1809540}"
export SteamGameId="${SteamGameId:-1809540}"
export SteamClientLaunch="${SteamClientLaunch:-1}"
export BEPINEX_MACOS_ARCH="${BEPINEX_MACOS_ARCH:-x86_64}"

cd "${game_dir}"
exec ./run_bepinex.sh "${app_name}" "$@"
