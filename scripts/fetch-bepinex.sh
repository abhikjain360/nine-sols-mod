#!/usr/bin/env bash
set -euo pipefail

version="5.4.23.5"
archive="BepInEx_macos_universal_${version}.zip"
url="https://github.com/BepInEx/BepInEx/releases/download/v${version}/${archive}"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
external="${root}/external"
dest="${external}/BepInEx"

if [[ -f "${dest}/BepInEx/core/BepInEx.dll" && -f "${dest}/BepInEx/core/0Harmony.dll" ]]; then
  exit 0
fi

mkdir -p "${external}"
curl -fsSL -o "${external}/${archive}" "${url}"
rm -rf "${dest}"
mkdir -p "${dest}"
unzip -q "${external}/${archive}" -d "${dest}"
