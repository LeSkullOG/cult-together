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
            string updateJson = "{\"tag_name\":\"v0.3.0\",\"html_url\":\"https://github.com/LeSkullOG/cult-together/releases/tag/v0.3.0\",\"assets\":[{\"name\":\"Cult-Together-Setup.exe\",\"state\":\"uploaded\",\"browser_download_url\":\"https://github.com/LeSkullOG/cult-together/releases/download/v0.3.0/Cult-Together-Setup.exe\"}]}";
            Check(Updates.Parse(updateJson, new Version(0, 2, 0)).Available, "New stable release with Windows installer is offered");
            Check(!Updates.Parse(updateJson, new Version(0, 3, 0, 0)).Available, "Equivalent three-part and four-part versions are up to date");
            Check(!Updates.Parse(updateJson, new Version(0, 4, 0)).Available, "Update check never offers a downgrade");
            Check(!Updates.Parse(updateJson.Replace("Cult-Together-Setup.exe", "Other.exe"), new Version(0, 2, 0)).Available, "Release without a matching installer is not offered");
            Reject(() => Updates.Parse(updateJson.Replace("\"assets\":", "\"draft\":true,\"assets\":"), new Version(0, 2, 0)), "Draft release is rejected");
            Reject(() => Updates.Parse(updateJson.Replace("\"assets\":", "\"prerelease\":true,\"assets\":"), new Version(0, 2, 0)), "Prerelease is excluded from stable updates");
            Reject(() => Updates.Parse(updateJson.Replace("https://github.com/LeSkullOG/cult-together/releases/tag/", "https://example.com/releases/tag/"), new Version(0, 2, 0)), "Off-repository release link is rejected");
            Check(!Updates.Parse(updateJson.Replace("/releases/download/", "/other/download/"), new Version(0, 2, 0)).Available, "Unexpected installer download path is not offered");
            Reject(() => Updates.Parse("not JSON", new Version(0, 2, 0)), "Malformed update response is rejected");
            Check(Theme.Resource("FlockSetup.Licenses.BepInEx.txt").Contains("MIT License"), "Original BepInEx license is embedded");
            Check(Theme.Resource("FlockSetup.Docs.CotlApi.txt").Length > 100 && Theme.Resource("FlockSetup.Docs.Flock.txt").Length > 100, "Original reference documents are embedded separately");
            Check(info.Files.Count >= 30, "Embedded bundle contains all mod components");
            Check(info.Files.All(file => !file.Path.EndsWith("Assembly-CSharp.dll", StringComparison.OrdinalIgnoreCase) && !file.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)), "No game executable or game assemblies included");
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
