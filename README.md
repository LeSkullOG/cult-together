# Cult Together

Community co-op setup for **Cult of the Lamb** on Windows x64 / Steam. Cult Together packages the original Flock mod, its dependencies, and a separate experimental Shared Crusades companion in one installer.

Download **Cult-Together-Setup.exe** from [Releases](https://github.com/LeSkullOG/cult-together/releases). Close the game, run setup, check the automatically detected game folder, then select **Install bundle**. Steam must already have installed the game. This bundle targets game version **1.5.26.1060** and checks the game assembly before installing.

The installer creates local save/file backups, preserves unrelated mods, and restores changed files if installation fails. It works offline. On startup it also checks the public GitHub release feed; **About → Updates** provides a manual check and release link. Downloads open in your browser, and the new installer applies updates with the game closed.

## Included projects

| Project | Version | Credit |
| --- | --- | --- |
| BepInEx x64 | 5.4.23.5 | [BepInEx contributors / Bepis](https://github.com/BepInEx/BepInEx) |
| COTL API | 0.3.4 | [xhayper and contributors](https://github.com/xhayper/COTL_API) |
| Flock | 0.1.33 | [circuitwrenchy](https://www.nexusmods.com/cultofthelamb/mods/127) |
| Shared Crusades | 0.1.2 | Cult Together local companion build |

Cult Together is an independent community package. Original projects retain their authorship and applicable terms. The BepInEx MIT license and original project documents are available in **About → Licenses & documents**. This project is not affiliated with the game developers.

## Current validation

- All included plugins load on the host PC.
- Solo and two-player local couch co-op returns to the cult have passed live tests with companion 0.1.2.
- The 0.3.0 preview passes 97 automated checks covering UI initialization, payloads, Steam discovery, backups, repair, tracked uninstall, rollback and update verification. The published 0.2.0 release passed 74 checks.
- **Two-PC shared-crusade gameplay remains unverified.** Guest relic activation is blocked; special bosses, complex combat effects and DLC encounters need further work.

Both online players need matching game/mod versions. See [companion details](SharedCrusades/README.md) and the [live test plan](SharedCrusades/TESTING.md).

## Source and builds

`FriendInstaller` contains the .NET Framework 4.7.2 Windows installer. The 0.3.0 preview uses WPF and adds setup inspection, repair, tracked uninstall and verified downloads inside the app. Its revised interface is under review; the public release remains 0.2.0. `SharedCrusades` contains the separate companion plugin; the original Flock DLL is unchanged. `SharedCrusades.Tests` contains offline packet/assembly checks.

Building requires Windows, PowerShell 7, the .NET 9 SDK, a local copy of the matching Steam game, and the original dependencies. Game assemblies, decompiled game/mod code, third-party binary input folders, saves, logs, backups and generated payloads are excluded from Git.

Prepare these local inputs before building:

1. Extract official BepInEx x64 5.4.23.5 into `dependencies/BepInEx_win_x64_5.4.23.5`. The companion project also expects its core DLLs under `BepInEx/BepInEx/core`.
2. Place Flock 0.1.33 under `Flock/BepInEx/plugins/Flock`, and COTL API 0.3.4 plus assets under `xhayper/plugins/io.github.xhayper.COTL_API`.
3. Build/package the companion, then build the installer:

```powershell
.\SharedCrusades\Build.ps1 -GameManagedDir 'D:\SteamLibrary\steamapps\common\Cult of the Lamb\Cult Of The Lamb_Data\Managed'
.\FriendInstaller\Build.ps1 -GameFolder 'D:\SteamLibrary\steamapps\common\Cult of the Lamb'
```

The output is `dist/Cult-Together-Setup.exe`. `--preview` opens a visual preview that cannot install or launch the game. For fixture-based checks, run the EXE with `--self-test --report <absolute-json-path> --game-assembly <absolute-Assembly-CSharp.dll-path>` and wait for process completion. These checks leave the real game unchanged.

Maintainers can publish a tested build with [Publish-Release.ps1](FriendInstaller/Publish-Release.ps1). Release tags use `vMAJOR.MINOR.PATCH`; the tag must match the installer version. The updater offers only stable releases with the expected Windows installer asset.
