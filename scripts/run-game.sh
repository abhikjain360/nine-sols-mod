#!/usr/bin/env bash
set -euo pipefail

game_dir="${GAME_DIR:-${HOME}/Library/Application Support/Steam/steamapps/common/Nine Sols}"
app_name="${APP_NAME:-NineSols.app}"

export SteamAppId="${SteamAppId:-1809540}"
export SteamGameId="${SteamGameId:-1809540}"
export SteamClientLaunch="${SteamClientLaunch:-1}"
export BEPINEX_MACOS_ARCH="${BEPINEX_MACOS_ARCH:-x86_64}"

cd "${game_dir}"
exec ./run_bepinex.sh "${app_name}" "$@"
