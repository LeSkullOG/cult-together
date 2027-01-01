# Cult Together installer

The single-file Windows x64 installer is `dist/Cult-Together-Setup.exe`. It contains BepInEx 5.4.23.5 x64, COTL API 0.3.4, original Flock 0.1.33 and the exact Shared Crusades 0.1.2 companion installed on the host PC. It sets the startup configuration and backs up saves/replaced files before writing. Backup storage remains `%LOCALAPPDATA%/FlockCoopSetup/Backups` for continuity with earlier installers.

Setup 0.3.0 is a preview with a WPF interface, setup checks, repair, tracked uninstall and verified update downloads. The published release remains 0.2.0 until the revised interface is reviewed. Source and releases: https://github.com/LeSkullOG/cult-together

The installer checks for a stable release on startup and manually in Updates. Release notes appear inside the app. Download and open verifies the Windows asset's SHA-256, size and x64 architecture before opening it with the selected game folder carried over. Failed verification never launches an installer. Downloads can be cancelled.

Check my setup verifies the game build, dependency files, plugin hashes and startup setting without writing files. Install and Repair create backups automatically. Ownership is recorded in `.cult-together-install.json` in the game folder. Uninstall removes tracked additions, restores pre-install files and keeps files changed afterward. It verifies original-file backups before removing anything and rolls back interrupted changes. Older installations need an Install/Repair with this version to create tracking; files already present are treated as pre-existing and restored on uninstall.

`--preview` disables installation, repair, uninstall, game launch and update downloads. Read-only checks remain available. `--self-test --report <absolute-path> --game-assembly <absolute-path>` runs 97 checks, including UI initialization, repair, ownership, uninstall rollback, changed-file preservation and update verification. These checks use temporary fixtures and do not modify the real game. A verified live download of release 0.2.0 also passed.

Build using `Build.ps1 -GameFolder <your-game-folder>` after preparing local dependency inputs as described in the root README. Signing integration is prepared; a trusted certificate still needs to be obtained. See SIGNING.md. Publish-Release.ps1 requires committed source and a successful self-test report matching the exact release EXE hash. Test again after signing, as signing changes that hash.

Solo and local couch co-op portal returns are verified with companion 0.1.2. Two-PC shared crusades remain experimental and unverified. Original upstream projects retain their credits and terms. Game files, saves and personal logs are not bundled.
