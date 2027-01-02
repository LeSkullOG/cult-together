# Cult Together — COTL MP Steam test profile

This branch prepares a local test installer for **COTL MP Steam 0.1.0** by [infernodragon0](https://www.nexusmods.com/cultofthelamb/mods/132), replacing the Flock + Shared Crusades stack. It targets Windows x64 / Steam game **1.5.26.1060**.

**This test EXE is not a public release.** The mod author requires redistribution permission. The supplied mod DLL is used unchanged for the owner's local testing; neither it nor generated installer payloads are committed to Git. The existing public release 0.2.0 still uses the original Flock setup.

## Local installer

`dist/Cult-Together-Setup.exe` version 0.4.1 includes:

| Component | Version | Credit |
| --- | --- | --- |
| BepInEx x64 | 5.4.23.5 | Bepis / BepInEx contributors |
| COTL API | 0.3.4 | xhayper and contributors |
| COTL MP Steam | 0.1.0 | infernodragon0 |
| Menu compatibility fix | 0.1.1 | Cult Together local companion |

Install and Repair verify the game and payload, back up saves/replaced files, and disable standard Flock and Shared Crusades DLLs before loading the new multiplayer stack. Uninstall reverses tracked changes and can restore the prior profile. Saves and unrelated mods are kept. A changed multiplayer DLL blocks restoration of the old stack until repaired, preventing both stacks being enabled together.

The app provides read-only setup checks, backup access, release notes, cancellable verified downloads and a WPF interface. Update offers must be marked `[profile:cotl-mp-steam]` to avoid mixing multiplayer implementations. A trusted signing certificate still needs to be obtained; see [signing](FriendInstaller/SIGNING.md).

## Validation

The new mod initialized on the host PC with COTL API; Flock and Shared Crusades were absent from the startup plugin list. All types loaded and no BepInEx errors were logged. Warnings remain for missing OnEnable methods on BlastPush, BarrierAbility and Vortex. The user confirmed the later game exit was manual.

**Online crusades have not yet been validated here.** Test host/guest joining, rooms, rewards, bosses, death/revival, return to cult, save/reload and disconnects using backed-up saves.

The standalone EXE passes 108 fixture checks covering layout, payload hashes, Steam discovery, backups, repair, rollback, old-profile switching/restoration, changed-file preservation and verified updates. These tests leave the real game unchanged.

## Build inputs

Requires Windows, PowerShell 7, the .NET SDK and a local copy of the matching game. Prepare these folders locally:

1. Official BepInEx x64 5.4.23.5 extracted into `dependencies/BepInEx_win_x64_5.4.23.5`.
2. COTL API 0.3.4 and assets under `xhayper/plugins/io.github.xhayper.COTL_API`.
3. Your authorized downloaded `COTL_MP_Steam` folder under `lookinto/COTL_MP_Steam`, including its DLL and localization file.

```powershell
.\FriendInstaller\Build.ps1 -GameFolder 'D:\SteamLibrary\steamapps\common\Cult of the Lamb'
```

Run the final EXE with `--self-test --report <absolute-json-path> --game-assembly <absolute-Assembly-CSharp.dll-path>` and wait for completion. `--preview` permits only read-only operations. The release publisher blocks this local test bundle until redistribution permission is recorded.

`SharedCrusades` and `SharedCrusades.Tests` retain the previous companion source for reference; that companion is not bundled or active in this profile. Original project authors retain their applicable terms. This is an independent community project, not affiliated with the game developers.
