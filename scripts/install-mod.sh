#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

install_common() {
  # Shared mod + config install once BepInEx itself is in place.
  local game_dir="$1"
  mkdir -p "${game_dir}/BepInEx/plugins"
  mkdir -p "${game_dir}/BepInEx/config"
  mkdir -p "${game_dir}/BepInEx/patchers"

  rm -f "${game_dir}/BepInEx/plugins/NineSolsAssist.dll"
  cp "${root}/dist/NineSolsAssist.Patcher.dll" "${game_dir}/BepInEx/patchers/NineSolsAssist.Patcher.dll"
  cp "${root}/dist/NineSolsAssist.Runtime.dll" "${game_dir}/BepInEx/patchers/NineSolsAssist.Runtime.dll"
  cp "${root}/dist/NineSolsAssist.Runtime.dll" "${game_dir}/BepInEx/plugins/NineSolsAssist.Runtime.dll"
  if [[ ! -f "${game_dir}/BepInEx/config/NineSolsAssist.json" ]]; then
    cp "${root}/config/NineSolsAssist.json" "${game_dir}/BepInEx/config/NineSolsAssist.json"
  fi
  if [[ -f "${game_dir}/BepInEx/config/BepInEx.cfg" ]]; then
    perl -0pi -e 's/(ApplyRuntimePatches\s*=\s*)true/${1}false/' "${game_dir}/BepInEx/config/BepInEx.cfg"
  fi
  printf '1809540\n' > "${game_dir}/steam_appid.txt"
}

case "$(uname -s)" in
Linux)
  # Nine Sols on Linux is the Windows build under Proton: install Windows BepInEx
  # (winhttp.dll doorstop) and let Proton load it via a WINEDLLOVERRIDES launch option.
  game_dir="${GAME_DIR:-${HOME}/.local/share/Steam/steamapps/common/Nine Sols}"

  if [[ ! -f "${game_dir}/NineSols.exe" ]]; then
    echo "Game not found: ${game_dir}/NineSols.exe" >&2
    echo "Set GAME_DIR if your Steam library is elsewhere." >&2
    exit 1
  fi

  "${root}/scripts/build.sh"

  cp -R "${root}/external/BepInEx/BepInEx" "${game_dir}/"
  cp "${root}/external/BepInEx/winhttp.dll" "${game_dir}/"
  cp "${root}/external/BepInEx/doorstop_config.ini" "${game_dir}/"
  # Optional files present in some BepInEx archives.
  for opt in .doorstop_version changelog.txt; do
    if [[ -f "${root}/external/BepInEx/${opt}" ]]; then
      cp "${root}/external/BepInEx/${opt}" "${game_dir}/"
    fi
  done

  install_common "${game_dir}"

  echo "Installed Windows BepInEx + mod into: ${game_dir}"
  echo
  echo "IMPORTANT: set this game's Steam launch options to:"
  echo '  WINEDLLOVERRIDES="winhttp=n,b" %command%'
  echo "(Steam > Nine Sols > right-click > Properties > General > Launch Options)"
  echo "Without it, Proton ignores BepInEx's winhttp.dll and the mod will not load."
  echo
  echo "Then launch with:"
  echo "  ${root}/scripts/run-game.sh   # or just Play in Steam"
  ;;

*)
  # macOS (original path): native BepInEx with libdoorstop.dylib + run_bepinex.sh.
  game_dir="${GAME_DIR:-${HOME}/Library/Application Support/Steam/steamapps/common/Nine Sols}"
  app_name="${APP_NAME:-NineSols.app}"

  if [[ ! -d "${game_dir}/${app_name}" ]]; then
    echo "Game app not found: ${game_dir}/${app_name}" >&2
    echo "Set GAME_DIR and APP_NAME if your install path differs." >&2
    exit 1
  fi

  "${root}/scripts/build.sh"

  cp -R "${root}/external/BepInEx/BepInEx" "${game_dir}/"
  cp "${root}/external/BepInEx/libdoorstop.dylib" "${game_dir}/"
  cp "${root}/external/BepInEx/.doorstop_version" "${game_dir}/"
  cp "${root}/external/BepInEx/run_bepinex.sh" "${game_dir}/"
  chmod +x "${game_dir}/run_bepinex.sh"

  install_common "${game_dir}"
  printf '1809540\n' > "${game_dir}/${app_name}/Contents/MacOS/steam_appid.txt"

  echo "Removed old NineSolsAssist.dll plugin from ${game_dir}/BepInEx/plugins"
  echo "Installed NineSolsAssist.Patcher.dll to ${game_dir}/BepInEx/patchers"
  echo "Installed NineSolsAssist.Runtime.dll to ${game_dir}/BepInEx/patchers and plugins"
  echo "Launch with:"
  echo "  ${root}/scripts/run-game.sh"
  ;;
esac
