# Cult Together installer

The single-file Windows x64 installer is `dist/Cult-Together-Setup.exe`. It contains BepInEx 5.4.23.5 x64, COTL API 0.3.4, original Flock 0.1.33 and the exact Shared Crusades 0.1.2 companion installed on the host PC. It sets the startup configuration and backs up saves/replaced files before writing. Backup storage remains `%LOCALAPPDATA%/FlockCoopSetup/Backups` for continuity with earlier installers.

Setup 0.2.0 introduces Cult Together branding, an original icon, a cleaner layout, separate Overview/Credits/Documents/Test Status pages, and GitHub release checks. Source and updates: https://github.com/LeSkullOG/cult-together

The installer checks for a stable release on startup, with a 12-second timeout that does not block installation. About → Updates offers a manual check. Release links are restricted to the project's HTTPS GitHub paths; updates require the correctly named Windows installer asset. Downloads open in the browser; no background installation happens.

`--preview` opens the UI without permitting installation or game launch. `--self-test --report <absolute-path> --game-assembly <absolute-path>` runs 74 fixture-based checks and exits. Tests verify installation, individual payload hashes, automatic Steam discovery, config preservation, backups, rollback, stable-version comparison and update-link validation. They do not modify the real game.

Build using `Build.ps1 -GameFolder <your-game-folder>` after preparing local dependency inputs and building the companion as described in the root README. Publish a tested EXE using `Publish-Release.ps1 -Tag v0.2.0 -NotesFile <release-notes-file>`. Publishing requires existing Git Credential Manager access, committed source, and a successful self-test report matching the exact EXE hash.

Solo and local couch co-op portal returns are verified with companion 0.1.2. Two-PC shared crusades remain experimental and unverified. Original upstream projects retain their credits and terms. Game files, saves and personal logs are not bundled.
