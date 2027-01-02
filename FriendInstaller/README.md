# Cult Together local test installer 0.4.1

The EXE bundles BepInEx 5.4.23.5 x64, COTL API 0.3.4 and the user's supplied COTL MP Steam 0.1.0. Flock and Shared Crusades are excluded from the payload. Their standard DLLs are backed up and disabled when Install or Repair switches an existing setup.

Backups remain under `%LOCALAPPDATA%/FlockCoopSetup/Backups`. `.cult-together-install.json` tracks replaced files, disabled legacy DLLs, the original baseline and any previous profile record. Repeat installation and repair retain that baseline. Uninstall verifies original backups before writes, preserves user-changed files and restores the prior DLLs/record. It refuses to restore old multiplayer if the current multiplayer DLL changed, preventing mixed active stacks.

This profile needs the Windows x64 Steam game build 1.5.26.1060. Both PCs need matching versions. Host from a loaded save at the cult; the guest joins from the main menu or Steam.

Setup checks verify files and startup settings without changing them. Updates show release notes and verify downloads by SHA-256, length and x64 architecture before opening. Only updates marked `[profile:cotl-mp-steam]` are offered. `--preview` disables installation, repair, uninstall, game launch and downloads. `--game-folder` carries a path into an updated installer.

108 fixture-based checks cover the embedded payload, game discovery, layout spacing, backups, repair, migration rollback, prior-profile restoration and update verification. The host's actual switched installation also passed the read-only setup check.

The DLL is unchanged. This EXE is for local testing and is not uploaded publicly: the mod author requires redistribution permission. The public release publisher rejects this test bundle. See the root README for required local build inputs and SIGNING.md for the prepared signing workflow; a trusted certificate is still needed.

Startup succeeded with no BepInEx errors. Warnings for missing OnEnable hooks on BlastPush, BarrierAbility and Vortex remain. Online crusade gameplay still needs two-PC testing.

## Building locally

Requires Windows, PowerShell 7, the .NET SDK and the matching installed Steam game. Prepare these local inputs (excluded from Git):

- BepInEx x64 5.4.23.5 in `dependencies/BepInEx_win_x64_5.4.23.5`, with the loader installed in the game folder for the menu-fix project's references.
- COTL API 0.3.4 and assets in `xhayper/plugins/io.github.xhayper.COTL_API`.
- The authorized COTL MP Steam download in `lookinto/COTL_MP_Steam`, including its DLL and localization file.

Run `FriendInstaller/Build.ps1 -GameFolder <game-folder>`. It builds the separate menu fix and produces `dist/Cult-Together-Setup.exe`. The current test profile requires the exact inspected multiplayer DLL hash.

Run the EXE with `--self-test --report <absolute-json-path> --game-assembly <absolute-Assembly-CSharp.dll-path>` and wait for completion. The current binary passed 108 checks. `COTLMenuFix/Verify.ps1` separately verifies the original menu hook layout and the companion's restoration/Escape methods.

Menu Fix 0.1.1 is installed on the host and bundled in setup 0.4.1. The preceding 0.1.0 close-control/mouse-Resume path passed live testing. The new Escape fallback still needs an in-game check.