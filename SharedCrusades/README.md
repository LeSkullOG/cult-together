# Flock Shared Crusades 0.1.2 — experimental prototype

This companion plugin is an attempt to add shared online crusades to the supplied Flock 0.1.33. It compiles against the installed game and passes offline packet and assembly-hook checks. Solo and two-player couch co-op portal returns have been verified live on the host PC with version 0.1.2. **Two-PC crusades remain unvalidated. Use a copied/backed-up save for testing.**

Version 0.1.2 selects one native portal exit driver in solo play or two-player couch co-op, with no Flock online session active. It keeps both couch players in the native player list and leaves native result screens, rewards, saving, and the whole-session return to the cult in charge. Only the initiating player drives the departure animation. It does not directly award loot, edit saves, or force-load the cult scene. An `OFFLINE_RETURN` diagnostic records the player count and portal flags. The earlier solo test recorded `arrivalMode=False`, so debug mode was not established as the cause of that failure.

The original Flock DLL is unchanged. Removing the companion folder returns to the original mod's behavior.

## Installation on both PCs

1. Install the original BepInEx loader, COTL API 0.3.4, and Flock 0.1.33 using the original `Flock/INSTALL.md` instructions.
2. Close the game. Extract this archive into the game folder containing `Cult Of The Lamb.exe`. The new file should be:

   `BepInEx/plugins/FlockSharedCrusades/Flock.SharedCrusades.dll`

3. Both players need this exact companion DLL and matching game/Flock assemblies. The companion compares assembly identities through Steam lobby metadata and activates only for a compatible two-player session.
4. Launch through Steam. Look for `Flock Shared Crusades (experimental)` and `Shared-crusade simulation guards installed` in `BepInEx/LogOutput.log`.

Use the **Windows x64** BepInEx loader. In `BepInEx/config/BepInEx.cfg`, set `HideManagerGameObject = true` under `[Chainloader]`, then restart. Without this setting the game can unload the plugins during startup. The local `Install.ps1` now checks loader architecture and applies this setting while preserving other configuration.

This archive contains the companion only; it does not include the game or replace the original loader, API, or Flock.

## Intended play flow

Start Flock normally: the host loads a save, the guest joins from the main menu, the guest readies, and the host starts the online session. The host then starts the crusade and chooses its route. The guest should follow automatically into the same dungeon and rooms. Guest attempts to choose an independent route are blocked during shared play.

The host simulates enemies, projectiles, damage, loot, and the persistent world. The guest sends movement/buttons through Flock and forwards equipment/tarot selections and revival requests through the companion. The guest renders snapshots of the host's combat entities. Frames also carry player health and fervour. Dungeon seeds, room coordinates, run metadata, and map-node regeneration data are shared. The two sides compare dungeon layouts before releasing shared combat.

The host's save remains authoritative. The companion applies snapshots through Flock's existing guarded world loader; it does not deliberately enable guest saving. Its actual runtime interaction with saving still requires the tests in TESTING.md.

## Known limits

- **Two-PC shared-crusade gameplay has not been validated live.** Solo and local couch co-op portal returns have passed live tests. Build success and offline tests do not establish correct combat or progression.
- Guest relic activation is deliberately blocked in this prototype. Host relics use native game behavior. Guest instant-use relics are affected by this limit too.
- Entity replication currently sends root transforms, the first Health component, and the first Spine animation track. Multipart bosses, special scripted mechanics, environmental hazards, and complex effects need further work and live validation.
- Weapon, curse, and tarot forwarding has not been validated for every upgrade, item, or native side effect.
- Purgatory is blocked. DLC crusades and special story encounters are unvalidated. Begin testing with a standard base-game crusade.
- Host-led routing only; no late joining, host migration, or reconnect support is added.
- World snapshots are limited to 800,000 bytes and room frames to 512 tracked roots. A mismatch, missing replica asset, or loading timeout stops the shared session rather than continuing with divergent combat.
- Another mod changing dungeon generation, co-op input, health, or the object pool may conflict with this companion.

## Validation and source

See `VALIDATION.txt` for the checks performed on this build and `TESTING.md` for the required live test sequence. Local source is in the workspace's `SharedCrusades` folder. `Build.ps1` builds, runs the offline checks, and packages the companion; it does not install or launch the game.

To rebuild against another location:

```powershell
.\SharedCrusades\Build.ps1 -GameManagedDir 'D:\SteamLibrary\steamapps\common\Cult of the Lamb\Cult Of The Lamb_Data\Managed'
```

## Removal

Close the game and remove `BepInEx/plugins/FlockSharedCrusades`. Keep the original Flock, COTL API, and BepInEx files if you want the original mod to remain installed.
