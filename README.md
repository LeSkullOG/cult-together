# Cult Together

A Windows installer and setup manager for **Cult of the Lamb online co-op**.

It sets up BepInEx, COTL API and COTL MP Steam, checks your installation, and includes a fix for the multiplayer menu getting stuck. Saves and replaced files are backed up automatically, with repair and uninstall options built in.

## Using the EXE

Close the game, open `Cult-Together-Setup.exe`, confirm your Steam game folder and select **Install bundle**. Both players need matching game and mod versions. The host loads their cult and opens **Multiplayer**; the guest joins through the main menu or Steam.

**Current build:** 0.4.1 · Windows x64 · Steam game 1.5.26.1060.

This is an unsigned local test build. Online crusades and the latest Escape-key fix still need live testing. The new installer is local-only; public redistribution requires the multiplayer mod author's permission. The existing GitHub v0.2.0 release uses the earlier Flock setup.

Built on [BepInEx](https://github.com/BepInEx/BepInEx), [COTL API](https://github.com/xhayper/COTL_API) and [COTL MP Steam by infernodragon0](https://www.nexusmods.com/cultofthelamb/mods/132).

[Build and developer notes](FriendInstaller/README.md) · [Menu fix](COTLMenuFix/README.md)
