using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace FlockSetup;

internal static class SelfTests
{
    private static int checks;
    private static readonly List<string> tests = new List<string>();
    private static void Check(bool value, string name)
    {
        ++checks;
        if (!value) throw new InvalidOperationException(name);
        tests.Add(name);
    }
    private static void Reject(Action action, string name)
    {
        bool rejected = false;
        try { action(); } catch (Exception) { rejected = true; }
        Check(rejected, name);
    }
    private static string Argument(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing " + name);
        return args[index + 1];
    }
    internal static int Run(string[] args)
    {
        string report = Argument(args, "--report");
        string fixtureRoot = Path.Combine(Path.GetTempPath(), "FlockInstallerTests-" + Guid.NewGuid().ToString("N"));
        object result;
        int exit = 0;
        try
        {
            Directory.CreateDirectory(fixtureRoot);
            BundleInfo info = Installer.ReadInfo();
            Installer.VerifyPackage(info);
            ModernSetup.ValidateUi();
            Check(true, "Modern UI loads embedded layout, styles, icon and named controls");
            string updateJson = "{\"tag_name\":\"v0.3.0\",\"html_url\":\"https://github.com/LeSkullOG/cult-together/releases/tag/v0.3.0\",\"assets\":[{\"name\":\"Cult-Together-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://github.com/LeSkullOG/cult-together/releases/download/v0.3.0/Cult-Together-Setup.exe\"}]}";
            updateJson = updateJson.Replace("\"tag_name\":", "\"body\":\"[profile:cotl-mp-steam]\",\"tag_name\":");
            Check(Updates.Parse(updateJson, new Version(0, 2, 0)).Available, "New stable release with Windows installer is offered");
            Check(!Updates.Parse(updateJson.Replace("[profile:cotl-mp-steam]", "[profile:flock]"), new Version(0, 2, 0)).Available, "Updates for a different multiplayer profile are not offered");
            Check(!Updates.Parse(updateJson, new Version(0, 3, 0, 0)).Available, "Equivalent three-part and four-part versions are up to date");
            Check(!Updates.Parse(updateJson, new Version(0, 4, 0)).Available, "Update check never offers a downgrade");
            Check(!Updates.Parse(updateJson.Replace("Cult-Together-Setup.exe", "Other.exe"), new Version(0, 2, 0)).Available, "Release without a matching installer is not offered");
            Reject(() => Updates.Parse(updateJson.Replace("\"assets\":", "\"draft\":true,\"assets\":"), new Version(0, 2, 0)), "Draft release is rejected");
            Reject(() => Updates.Parse(updateJson.Replace("\"assets\":", "\"prerelease\":true,\"assets\":"), new Version(0, 2, 0)), "Prerelease is excluded from stable updates");
            Reject(() => Updates.Parse(updateJson.Replace("https://github.com/LeSkullOG/cult-together/releases/tag/", "https://example.com/releases/tag/"), new Version(0, 2, 0)), "Off-repository release link is rejected");
            Check(!Updates.Parse(updateJson.Replace("/releases/download/", "/other/download/"), new Version(0, 2, 0)).Available, "Unexpected installer download path is not offered");
            Reject(() => Updates.Parse("not JSON", new Version(0, 2, 0)), "Malformed update response is rejected");
            Check(Theme.Resource("FlockSetup.Licenses.BepInEx.txt").Contains("MIT License"), "Original BepInEx license is embedded");
            Check(Theme.Resource("FlockSetup.Docs.CotlApi.txt").Length > 100 && Theme.Resource("CultTogether.Docs.Multiplayer.txt").Length > 100, "Reference documents and multiplayer information are embedded separately");
            Check(info.Files.Count >= 30, "Embedded bundle contains all mod components");
            Check(info.Files.All(file => !file.Path.EndsWith("Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) && !file.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)), "No game executable or game assemblies included");
            Check(!info.Files.Any(file => Installer.LegacyPlugins.Contains(file.Path)), "New multiplayer bundle excludes Flock and Shared Crusades");
            foreach (string path in new[] { "../escape.dll", "BepInEx/../../escape.dll", @"C:\escape.dll", @"\\server\share\file.dll", "BepInEx//file.dll" })
                Reject(() => Installer.Target(fixtureRoot, path), "Reject unsafe payload path: " + path);
            string config = "[Logging.Console]\r\nEnabled = true\r\n[Chainloader]\r\nHideManagerGameObject = false\r\n[Other]\r\nKeepMe = 123\r\n";
            string merged = Installer.MergeConfig(config);
            Check(merged.Contains("HideManagerGameObject = true") && merged.Contains("KeepMe = 123") && merged.Contains("Enabled = true"), "Merge startup fix while preserving existing settings");
            Check(Installer.MergeConfig(merged) == merged, "Configuration merge is idempotent");
            Check(Installer.MergeConfig("").Contains("[Chainloader]\r\nHideManagerGameObject = true"), "Create startup config on a clean install");
            Check(Installer.MergeConfig("[Chainloader]\r\nOther = true").Contains("HideManagerGameObject = true"), "Add a missing manager setting");
            string library = Path.Combine(fixtureRoot, "Steam Library With Spaces");
            string escaped = library.Replace(@"\", @"\\");
            string vdf = "\"libraryfolders\" { \"0\" { \"path\" \"" + escaped + "\" \"apps\" { \"1313140\" \"12345\" } } }";
            Check(SteamFinder.ParseLibraries(vdf).SequenceEqual(new[] { library }), "Parse modern Steam libraries with escaped paths and spaces");
            Check(SteamFinder.ParseLibraries("\"1\" \"" + escaped + "\"").SequenceEqual(new[] { library }), "Parse legacy Steam library format");
            string game = Path.Combine(library, @"steamapps\common\Lamb Custom Folder");
            Directory.CreateDirectory(game);
            WriteExecutable(Path.Combine(game, Installer.Executable), 0x8664);
            Directory.CreateDirectory(Path.Combine(library, "steamapps"));
            File.WriteAllText(Path.Combine(library, @"steamapps\appmanifest_1313140.acf"), "\"AppState\" { \"installdir\" \"Lamb Custom Folder\" }");
            Check(SteamFinder.FindInRoots(new[] { library }).SequenceEqual(new[] { game }), "Find game through its Steam app manifest");
            Check(SteamFinder.Find().Count >= 1, "Automatic scanner finds the installed game on the host PC");
            string managedAssembly = Installer.Target(game, Installer.AssemblyPath);
            Directory.CreateDirectory(Path.GetDirectoryName(managedAssembly));
            File.Copy(Argument(args, "--game-assembly"), managedAssembly);
            Check(Installer.Hash(managedAssembly) == info.GameAssemblySHA256, "Fixture uses the host's exact game assembly");
            File.WriteAllText(Path.Combine(game, "winhttp.dll"), "previous loader sentinel");
            string configFile = Installer.Target(game, @"BepInEx/config/BepInEx.cfg");
            Directory.CreateDirectory(Path.GetDirectoryName(configFile));
            File.WriteAllText(configFile, config);
            string unrelated = Installer.Target(game, @"BepInEx/plugins/OtherMod/keep.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(unrelated)); File.WriteAllText(unrelated, "keep unrelated mod");
            string saves = Path.Combine(fixtureRoot, "test-saves"); Directory.CreateDirectory(saves); File.WriteAllText(Path.Combine(saves, "slot_0.json"), "save sentinel");
            string exeHash = Installer.Hash(Path.Combine(game, Installer.Executable));
            string backups = Path.Combine(fixtureRoot, "backups");
            InstallResult installed = Installer.Install(game, _ => { }, backups, saves, false);
            foreach (BundleFile file in info.Files) Check(Installer.Hash(Installer.Target(game, file.Path)) == file.SHA256, "Installed file hash: " + file.Path);
            Check(Installer.Machine(Path.Combine(game, "winhttp.dll")) == 0x8664, "Installed loader is x64");
            Check(File.ReadAllText(configFile) == merged, "Installed startup config preserves settings");
            Check(File.ReadAllText(Path.Combine(installed.BackupFolder, @"existing-files\winhttp.dll")) == "previous loader sentinel", "Existing loader backed up");
            Check(File.ReadAllText(Path.Combine(installed.BackupFolder, @"saves\slot_0.json")) == "save sentinel", "Save backup verified");
            Check(File.ReadAllText(Path.Combine(saves, "slot_0.json")) == "save sentinel", "Original save unchanged");
            Check(File.ReadAllText(unrelated) == "keep unrelated mod", "Unrelated mod unchanged");
            Check(Installer.Hash(Path.Combine(game, Installer.Executable)) == exeHash, "Game executable unchanged");
            InstallResult repeated = Installer.Install(game, _ => { }, backups, saves, false);
            Check(repeated.BackupFolder != installed.BackupFolder && File.ReadAllText(configFile) == merged, "Repeat install makes a separate backup without changing settings");
            Check(Installer.Inspect(game).Healthy, "Check my setup accepts a complete installation");
            string ownershipFile = Installer.Target(game, Installer.OwnershipName);
            Check(File.Exists(ownershipFile), "Installation records file ownership");
            string modFile = Installer.Target(game, "BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll");
            File.WriteAllText(modFile, "corrupted mod");
            Check(!Installer.Inspect(game).Healthy, "Check my setup finds a changed plugin");
            string apiFile = Installer.Target(game, "BepInEx/plugins/io.github.xhayper.COTL_API/COTL_API.dll");
            File.Delete(apiFile);
            Check(!Installer.Inspect(game).Healthy, "Check my setup finds a missing dependency");
            Installer.Install(game, _ => { }, backups, saves, false);
            Check(Installer.Inspect(game).Healthy, "Repair restores missing and corrupted components");
            Check(File.ReadAllText(unrelated) == "keep unrelated mod" && File.ReadAllText(Path.Combine(saves, "slot_0.json")) == "save sentinel", "Repair preserves other mods and saves");
            string ownershipBefore = File.ReadAllText(ownershipFile);
            File.WriteAllText(ownershipFile, ownershipBefore.Replace("BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll", "../escape.dll"));
            Reject(() => Installer.Uninstall(game, _ => { }, backups, false), "Uninstall refuses an unsafe ownership path before changes");
            File.WriteAllText(ownershipFile, ownershipBefore);
            string originalLoaderBackup = Path.Combine(installed.BackupFolder, @"existing-files\winhttp.dll");
            File.Move(originalLoaderBackup, originalLoaderBackup + ".held");
            Reject(() => Installer.Uninstall(game, _ => { }, backups, false), "Uninstall refuses a missing original-file backup before changes");
            Check(Installer.Inspect(game).Healthy, "Failed uninstall preflight leaves installed files unchanged");
            File.Move(originalLoaderBackup + ".held", originalLoaderBackup);
            Reject(() => Installer.Uninstall(game, _ => { }, backups, false, count => { if (count == 3) throw new IOException("Injected uninstall failure"); }), "Interrupted uninstall reports failure");
            Check(Installer.Inspect(game).Healthy && File.ReadAllText(ownershipFile) == ownershipBefore, "Uninstall rollback restores files and ownership record");
            var removed = Installer.Uninstall(game, _ => { }, backups, false);
            Check(removed.Removed > 0 && removed.Restored > 0 && removed.Skipped.Count == 0, "Uninstall removes added files and restores prior files");
            Check(File.ReadAllText(Path.Combine(game, "winhttp.dll")) == "previous loader sentinel", "Uninstall retains original baseline through repeat installs and repair");
            Check(File.ReadAllText(configFile) == config, "Uninstall restores the original configuration");
            Check(!File.Exists(modFile) && !File.Exists(apiFile) && !File.Exists(ownershipFile), "Full uninstall removes owned plugins and ownership record");
            Check(File.ReadAllText(unrelated) == "keep unrelated mod" && File.ReadAllText(Path.Combine(saves, "slot_0.json")) == "save sentinel" && Installer.Hash(Path.Combine(game, Installer.Executable)) == exeHash, "Uninstall leaves saves, unrelated mods and game executable untouched");
            Installer.Install(game, _ => { }, backups, saves, false);
            File.WriteAllText(modFile, "manually replaced plugin");
            var partialRemoval = Installer.Uninstall(game, _ => { }, backups, false);
            Check(partialRemoval.Skipped.Contains("BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll") && File.ReadAllText(modFile) == "manually replaced plugin", "Uninstall keeps files changed after installation");
            Check(File.Exists(ownershipFile), "Partial uninstall retains a record of kept files");
            string migration = Path.Combine(fixtureRoot, "profile-migration"); Directory.CreateDirectory(migration); WriteExecutable(Path.Combine(migration, Installer.Executable), 0x8664);
            string migrationAssembly = Installer.Target(migration, Installer.AssemblyPath); Directory.CreateDirectory(Path.GetDirectoryName(migrationAssembly)); File.Copy(managedAssembly, migrationAssembly);
            foreach (string legacy in Installer.LegacyPlugins) { string legacyFile = Installer.Target(migration, legacy); Directory.CreateDirectory(Path.GetDirectoryName(legacyFile)); File.WriteAllText(legacyFile, "old plugin " + legacy); }
            string oldRecord = new JavaScriptSerializer().Serialize(new { GameFolder = migration, Entries = new object[0] });
            File.WriteAllText(Installer.Target(migration, Installer.OwnershipName), oldRecord);
            Check(!Installer.Inspect(migration).Healthy, "Setup check detects an older conflicting multiplayer profile");
            Reject(() => Installer.Install(migration, _ => { }, backups, saves, false, count => { if (count == info.Files.Count + 1) throw new IOException("Injected switch failure"); }), "Failed profile switch reports an error after disabling an old plugin");
            Check(Installer.LegacyPlugins.All(path => File.ReadAllText(Installer.Target(migration, path)) == "old plugin " + path) && File.ReadAllText(Installer.Target(migration, Installer.OwnershipName)) == oldRecord, "Failed profile switch restores both old plugins and their record");
            Installer.Install(migration, _ => { }, backups, saves, false);
            Check(Installer.LegacyPlugins.All(path => !File.Exists(Installer.Target(migration, path))) && Installer.Inspect(migration).Healthy, "Profile switch disables both old multiplayer plugins and installs COTL MP Steam");
            string migrationMod = Installer.Target(migration, "BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll");
            File.WriteAllText(migrationMod, "manually changed multiplayer");
            Reject(() => Installer.Uninstall(migration, _ => { }, backups, false), "Uninstall refuses to restore old multiplayer alongside a changed new multiplayer DLL");
            Check(Installer.LegacyPlugins.All(path => !File.Exists(Installer.Target(migration, path))) && File.ReadAllText(migrationMod) == "manually changed multiplayer", "Blocked uninstall leaves the changed plugin and disabled old stack unchanged");
            Installer.Install(migration, _ => { }, backups, saves, false);
            Installer.Uninstall(migration, _ => { }, backups, false);
            Check(Installer.LegacyPlugins.All(path => File.ReadAllText(Installer.Target(migration, path)) == "old plugin " + path), "Uninstall restores old multiplayer plugins after repairing the new profile");
            Check(File.ReadAllText(Installer.Target(migration, Installer.OwnershipName)) == oldRecord, "Uninstall restores the previous profile's ownership record");
            string testExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            string digest = "sha256:" + Installer.Hash(testExe).ToLowerInvariant();
            Updates.VerifyDownload(testExe, digest, new FileInfo(testExe).Length);
            Check(true, "Update verifier accepts matching size, checksum and x64 executable");
            Reject(() => Updates.VerifyDownload(testExe, "sha256:" + new string('0', 64), new FileInfo(testExe).Length), "Update verifier rejects a mismatched checksum");
            Reject(() => Updates.VerifyDownload(testExe, digest, new FileInfo(testExe).Length + 1), "Update verifier rejects a mismatched file size");
            Reject(() => Updates.VerifyDownload(testExe, null, new FileInfo(testExe).Length), "Update verifier requires a release checksum");
            string invalid = Path.Combine(fixtureRoot, "wrong-build"); Directory.CreateDirectory(invalid); WriteExecutable(Path.Combine(invalid, Installer.Executable), 0x8664);
            Reject(() => Installer.Install(invalid, _ => { }, backups, saves, false), "Wrong game build is rejected before writes");
            Check(!Directory.Exists(Path.Combine(invalid, "BepInEx")), "Rejected game receives no mod files");
            string rollback = Path.Combine(fixtureRoot, "rollback-game"); Directory.CreateDirectory(rollback); WriteExecutable(Path.Combine(rollback, Installer.Executable), 0x8664);
            string rollbackAssembly = Installer.Target(rollback, Installer.AssemblyPath); Directory.CreateDirectory(Path.GetDirectoryName(rollbackAssembly)); File.Copy(managedAssembly, rollbackAssembly);
            BundleFile first = info.Files[0]; string old = Installer.Target(rollback, first.Path); Directory.CreateDirectory(Path.GetDirectoryName(old)); File.WriteAllText(old, "restore me");
            Reject(() => Installer.Install(rollback, _ => { }, backups, saves, false, count => { if (count == 3) throw new IOException("Injected write failure"); }), "Interrupted installation reports failure");
            Check(File.ReadAllText(old) == "restore me", "Rollback restores replaced files");
            Check(info.Files.Skip(1).Take(2).All(file => !File.Exists(Installer.Target(rollback, file.Path))), "Rollback removes only newly written files");
            result = new { Passed = true, Checks = checks, Tests = tests, InstallerSHA256 = Installer.Hash(System.Reflection.Assembly.GetExecutingAssembly().Location), RealGameModified = false, Runtime = ".NET Framework 4.x", MultiplayerTested = false };
        }
        catch (Exception error) { exit = 1; result = new { Passed = false, Checks = checks, Error = error.ToString(), Tests = tests, RealGameModified = false }; }
        finally
        {
            // Only this method's unique temporary fixture is eligible for recursive cleanup.
            string resolved = Path.GetFullPath(fixtureRoot);
            string allowed = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\') + "\\FlockInstallerTests-";
            if (resolved.StartsWith(allowed, StringComparison.OrdinalIgnoreCase) && Directory.Exists(resolved))
                try { Directory.Delete(resolved, true); } catch { }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report)));
        File.WriteAllText(report, new JavaScriptSerializer().Serialize(result), Encoding.UTF8);
        return exit;
    }
    private static void WriteExecutable(string path, ushort machine)
    {
        using (var stream = new FileStream(path, FileMode.Create))
        using (var writer = new BinaryWriter(stream))
        {
            stream.SetLength(512); writer.Write((ushort)0x5A4D); stream.Position = 60; writer.Write(128);
            stream.Position = 128; writer.Write(0x4550U); writer.Write(machine);
        }
    }
}
