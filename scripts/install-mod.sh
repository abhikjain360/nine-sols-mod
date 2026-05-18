#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
game_dir="${GAME_DIR:-${HOME}/Library/Application Support/Steam/steamapps/common/Nine Sols}"
app_name="${APP_NAME:-NineSols.app}"

if [[ ! -d "${game_dir}/${app_name}" ]]; then
  echo "Game app not found: ${game_dir}/${app_name}" >&2
  echo "Set GAME_DIR and APP_NAME if your install path differs." >&2
  exit 1
fi

"${root}/scripts/build.sh"

mkdir -p "${game_dir}/BepInEx/plugins"
mkdir -p "${game_dir}/BepInEx/config"
mkdir -p "${game_dir}/BepInEx/patchers"
cp -R "${root}/external/BepInEx/BepInEx" "${game_dir}/"
cp "${root}/external/BepInEx/libdoorstop.dylib" "${game_dir}/"
cp "${root}/external/BepInEx/.doorstop_version" "${game_dir}/"
cp "${root}/external/BepInEx/run_bepinex.sh" "${game_dir}/"
chmod +x "${game_dir}/run_bepinex.sh"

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
printf '1809540\n' > "${game_dir}/${app_name}/Contents/MacOS/steam_appid.txt"

echo "Removed old NineSolsAssist.dll plugin from ${game_dir}/BepInEx/plugins"
echo "Installed NineSolsAssist.Patcher.dll to ${game_dir}/BepInEx/patchers"
echo "Installed NineSolsAssist.Runtime.dll to ${game_dir}/BepInEx/patchers and plugins"
echo "Launch with:"
echo "  ${root}/scripts/run-game.sh"
