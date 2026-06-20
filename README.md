# Nine Sols Assist

BepInEx 5 mod for the Mono build of Nine Sols. Vibe-coded slop, no guarantees it'll work.

Features:

- Configurable global game speed override, default `0.5`.
- Infinite medicinal pipe uses after the pipe ability is unlocked.
- Jin override, default `99999`.
- JSON config reloadable in-game with `\` by default.
- Preloader patcher that rewrites the game IL before load, so the core speed/pipe changes do not depend on plugin update callbacks.

## Development

```sh
direnv allow
nix develop -c ./scripts/build.sh
```

Build output is copied to `dist/`.

## macOS Install

```sh
./scripts/install-mod.sh
```

By default this installs into:

```text
~/Library/Application Support/Steam/steamapps/common/Nine Sols
```

Launch with BepInEx:

```sh
./scripts/run-game.sh
```

On Apple Silicon the launcher defaults to Rosetta/x86_64 because BepInEx 5's Harmony/MonoMod preloader patches crash against this game's arm64 Unity Mono runtime.

## Linux Install (Steam Proton)

On Linux, Nine Sols is the Windows Mono build run through Proton, so it uses the
**Windows x64** BepInEx with a `winhttp.dll` doorstop. The scripts detect Linux
automatically.

```sh
./scripts/install-mod.sh
```

By default this installs into:

```text
~/.local/share/Steam/steamapps/common/Nine Sols
```

Set `GAME_DIR` if your Steam library lives elsewhere.

Then set the game's Steam launch options so Proton loads BepInEx's `winhttp.dll`
(Steam > Nine Sols > Properties > General > Launch Options):

```text
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

Launch through Steam, or:

```sh
./scripts/run-game.sh   # runs: steam -applaunch 1809540
```

The BepInEx log is at:

```text
~/.local/share/Steam/steamapps/common/Nine Sols/BepInEx/LogOutput.log
```

Look for lines from `NineSolsAssist.Patcher` and `NineSolsAssist.Runtime`. The
config file is `Nine Sols/BepInEx/config/NineSolsAssist.json`.

## Windows Install

This should work on Windows if the Windows copy of Nine Sols is the Mono Unity build. Check for this file:

```text
Nine Sols\NineSols_Data\Managed\Assembly-CSharp.dll
```

If the Windows build is IL2CPP instead of Mono, this mod will not work as-is.

1. Build the mod on any machine with the repo dev environment:

```sh
nix develop -c ./scripts/build.sh
```

2. Install BepInEx 5 for Windows x64 into the Nine Sols install directory. For a Steam install this is usually:

```text
C:\Program Files (x86)\Steam\steamapps\common\Nine Sols
```

After extracting BepInEx, the game directory should contain files like:

```text
Nine Sols\
  BepInEx\
  doorstop_config.ini
  winhttp.dll
  NineSols.exe
```

3. Copy the built mod DLLs into BepInEx:

```text
dist\NineSolsAssist.Patcher.dll -> Nine Sols\BepInEx\patchers\NineSolsAssist.Patcher.dll
dist\NineSolsAssist.Runtime.dll -> Nine Sols\BepInEx\patchers\NineSolsAssist.Runtime.dll
dist\NineSolsAssist.Runtime.dll -> Nine Sols\BepInEx\plugins\NineSolsAssist.Runtime.dll
```

Do not copy `NineSolsAssist.dll` to `BepInEx\plugins`; that older plugin path is intentionally unused now.

4. Create or copy this config file:

```text
Nine Sols\BepInEx\config\NineSolsAssist.json
```

5. Launch `NineSols.exe` or launch the game through Steam. The mod should load through Windows BepInEx automatically.

The Windows BepInEx log is usually:

```text
Nine Sols\BepInEx\LogOutput.log
```

Look for lines from `NineSolsAssist.Patcher` and `NineSolsAssist.Runtime`.

## Config

After first launch, the config file is:

```text
~/Library/Application Support/Steam/steamapps/common/Nine Sols/BepInEx/config/NineSolsAssist.json
```

On Windows, it is:

```text
Nine Sols\BepInEx\config\NineSolsAssist.json
```

Default config:

```json
{
  "SpeedEnabled": true,
  "SpeedMultiplier": 0.5,
  "InfinitePipe": true,
  "JinEnabled": true,
  "JinAmount": 99999,
  "ReloadKey": "Backslash"
}
```
