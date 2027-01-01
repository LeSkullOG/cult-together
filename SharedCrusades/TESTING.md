# Live validation still required

A startup-only check has reached the main menu, confirmed the ONLINE entry, and found all three plugins loaded with no unload events or BepInEx errors after enabling HideManagerGameObject. No save was loaded. The Unity Player.log contained transient SkeletonAnimationLODGlobalManager startup exceptions before the main menu; no continuing occurrences were observed in the subsequent menu log tail. The multiplayer/gameplay steps below remain unperformed and require two PCs/accounts connected through Steam. Test on a copied or backed-up host save, with the same game, Flock 0.1.33, COTL API, and companion DLL on both machines. Start with a standard base-game dungeon and no additional gameplay mods.

1. Boot both games. Confirm both logs show the companion loaded without Harmony errors. Confirm an ordinary Flock session still starts at the cult.
2. Have the host enter a crusade. Confirm the guest follows automatically. Both logs should report the same shared stage seed and `Shared room ... ready; layout verified`. The host should log `Both players are present; shared combat released`.
3. Walk and dodge independently in the same room. Confirm both characters remain visible and both clients show the same room layout.
4. Have each player attack the same enemy separately. Confirm host-side damage, guest-side health/animation updates, and one enemy removal. Check ranged attacks and curses too.
5. Take damage on each player. Confirm the same heart totals on both PCs, with no duplicate damage. Confirm enemy projectiles shown to the guest correspond to the host's projectiles.
6. Collect resources with each character. Confirm the shared inventory increases once and the pickup disappears on both PCs. Test weapon/curse pickup and a tarot selection; check their effects on host-side combat.
7. Have the host enter another room. Confirm the guest follows, stale enemies/projectiles disappear, and shared combat resumes after the room check.
8. Choose the next crusade map node. Confirm in-place regeneration occurs on both PCs, with matching map state, room layouts, and characters. Repeat across floors and revisit an already completed room.
9. Knock out each player in turn and revive them using the other. Confirm heart cost, revival, and subsequent damage agree on both PCs. Test both players being knocked out.
10. Test an ordinary boss. Inspect multipart attacks and phase changes carefully: these are a known replication gap. Stop testing that encounter if the two screens diverge.
11. Return to the cult through the host. Confirm loot and progress persist in the host world. End the session, reload the host save, and verify persistence. Load the guest's own save and verify that it was not replaced by the host world.
12. Disconnect the guest and end the host session separately. Confirm normal Flock cleanup and guest return to the menu, with no save-guard errors. Removing the companion should restore original Flock behavior.

For a failure, retain `BepInEx/LogOutput.log` from **both** PCs before relaunching. Also retain the game's `Player.log` from `%USERPROFILE%/AppData/LocalLow/Massive Monster/Cult Of The Lamb`. Record which player hosted, the dungeon/floor/room, action, and approximate timestamp. Do not call the build validated until the relevant steps pass in a real session.
