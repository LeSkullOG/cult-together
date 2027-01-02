using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace FlockSetup;

internal sealed class BundleFile
{
    public string Path { get; set; }
    public string SHA256 { get; set; }
    public long Size { get; set; }
}
internal sealed class BundleInfo
{
    public string GameAssemblySHA256 { get; set; }
    public string GameVersion { get; set; }
    public string CompanionSHA256 { get; set; }
    public string SetupFingerprint { get; set; }
    public List<BundleFile> Files { get; set; }
}
internal sealed class InstallResult
{
    public string GameFolder { get; set; }
    public string BackupFolder { get; set; }
    public int FilesInstalled { get; set; }
    public int SaveFilesBackedUp { get; set; }
}

internal static partial class Installer
{
    internal const string Executable = "Cult Of The Lamb.exe";
    internal const string AssemblyPath = @"Cult Of The Lamb_Data\Managed\Assembly-CSharp.dll";
    internal const string ProfileId = "cotl-mp-steam";
    internal static readonly string[] LegacyPlugins = { "BepInEx/plugins/Flock/Flock.dll", "BepInEx/plugins/FlockSharedCrusades/Flock.SharedCrusades.dll" };
    private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

    internal static BundleInfo ReadInfo()
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlockSetup.Bundle.json"))
        using (var reader = new StreamReader(stream ?? throw new InvalidDataException("Installer manifest is missing.")))
            return Json.Deserialize<BundleInfo>(reader.ReadToEnd());
    }

    internal static string Hash(string file)
    {
        using (var stream = File.OpenRead(file)) return Hash(stream);
    }
    private static string Hash(Stream stream)
    {
        using (var algorithm = SHA256.Create()) return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "");
    }

    internal static string Target(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':') >= 0)
            throw new InvalidDataException("Invalid package path.");
        string normalized = relative.Replace('/', '\\');
        if (normalized.Split('\\').Any(part => part == ".." || part == "." || part.Length == 0)) throw new InvalidDataException("Invalid package path.");
        string fullRoot = Path.GetFullPath(root).TrimEnd('\\');
        string full = Path.GetFullPath(Path.Combine(fullRoot, normalized));
        if (!full.StartsWith(fullRoot + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Package path escaped its destination.");
        return full;
    }

    private static bool Allowed(string relative) => relative.StartsWith("BepInEx/", StringComparison.OrdinalIgnoreCase) ||
        new[] { "winhttp.dll", "doorstop_config.ini", ".doorstop_version", "changelog.txt" }.Contains(relative, StringComparer.OrdinalIgnoreCase);

    internal static int Machine(string file)
    {
        using (var stream = File.OpenRead(file))
        using (var reader = new BinaryReader(stream))
        {
            if (stream.Length < 64 || reader.ReadUInt16() != 0x5A4D) throw new InvalidDataException("Not a Windows executable: " + Path.GetFileName(file));
            stream.Position = 60;
            int offset = reader.ReadInt32();
            if (offset < 64 || offset > stream.Length - 6) throw new InvalidDataException("Invalid executable header.");
            stream.Position = offset;
            if (reader.ReadUInt32() != 0x4550) throw new InvalidDataException("Invalid executable signature.");
            return reader.ReadUInt16();
        }
    }

    internal static void VerifyPackage(BundleInfo info)
    {
        if (info == null || info.Files == null || info.Files.Count == 0 || info.Files.Count > 1000) throw new InvalidDataException("Invalid package manifest.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlockSetup.Payload.zip"))
        using (var zip = new ZipArchive(stream ?? throw new InvalidDataException("Installer payload is missing."), ZipArchiveMode.Read))
        {
            if (zip.Entries.Count != info.Files.Count) throw new InvalidDataException("Package contents do not match the manifest.");
            foreach (BundleFile file in info.Files)
            {
                Target(Path.GetTempPath(), file.Path);
                if (!Allowed(file.Path) || !paths.Add(file.Path)) throw new InvalidDataException("Unexpected or duplicate package file.");
                ZipArchiveEntry entry = zip.GetEntry(file.Path);
                if (entry == null || entry.Length != file.Size || file.Size < 0 || file.Size > 100 * 1024 * 1024) throw new InvalidDataException("Invalid package file: " + file.Path);
                using (Stream source = entry.Open()) if (!string.Equals(Hash(source), file.SHA256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Package verification failed: " + file.Path);
            }
        }
        if (!info.Files.Any(file => file.Path == "winhttp.dll") ||
            !info.Files.Any(file => file.Path == "BepInEx/plugins/io.github.xhayper.COTL_API/COTL_API.dll") ||
            !info.Files.Any(file => file.Path == "BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll" && file.SHA256 == info.CompanionSHA256) ||
            !info.Files.Any(file => file.Path == "BepInEx/plugins/CultTogetherMenuFix/CultTogether.MenuFix.dll") ||
            info.Files.Any(file => LegacyPlugins.Contains(file.Path, StringComparer.OrdinalIgnoreCase)))
            throw new InvalidDataException("Required mod components are missing.");
    }

    internal static string MergeConfig(string text)
    {
        if (Regex.IsMatch(text, @"(?m)^\s*HideManagerGameObject\s*="))
            return Regex.Replace(text, @"(?m)^\s*HideManagerGameObject\s*=.*$", "HideManagerGameObject = true");
        if (Regex.IsMatch(text, @"(?m)^\[Chainloader\][ \t]*\r?$"))
            return Regex.Replace(text, @"(?m)^\[Chainloader\][ \t]*\r?$", "[Chainloader]\r\nHideManagerGameObject = true");
        return text.TrimEnd() + "\r\n\r\n[Chainloader]\r\nHideManagerGameObject = true\r\n";
    }

    private static void CheckGame(string game, BundleInfo info)
    {
        if (!File.Exists(Path.Combine(game, Executable))) throw new InvalidOperationException("Choose the game folder containing " + Executable + ".");
        if (Machine(Path.Combine(game, Executable)) != 0x8664) throw new InvalidOperationException("This package needs the 64-bit Windows game.");
        string assembly = Path.Combine(game, AssemblyPath);
        if (!File.Exists(assembly) || !string.Equals(Hash(assembly), info.GameAssemblySHA256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("This game build does not match the host's setup (" + info.GameVersion + "). Both players must update to the same game version before installing this package.");
        if (File.Exists(Path.Combine(game, @"BepInEx\core\BepInEx.Core.dll"))) throw new InvalidOperationException("A BepInEx 6 installation was found. This bundle uses BepInEx 5; move that installation aside before proceeding.");
        string plugins = Path.Combine(game, @"BepInEx\plugins");
        if (Directory.Exists(plugins))
        {
            var canonical = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Flock.dll", Path.Combine(plugins, @"Flock\Flock.dll") },
                { "COTL_API.dll", Path.Combine(plugins, @"io.github.xhayper.COTL_API\COTL_API.dll") },
                { "Flock.SharedCrusades.dll", Path.Combine(plugins, @"FlockSharedCrusades\Flock.SharedCrusades.dll") }
                ,{ "COTL_MP_Steam.dll", Path.Combine(plugins, @"COTL_MP_Steam\COTL_MP_Steam.dll") }
            };
            foreach (string file in Directory.GetFiles(plugins, "*.dll", SearchOption.AllDirectories))
                if (canonical.TryGetValue(Path.GetFileName(file), out string expected) && !string.Equals(file, expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("An older copy of " + Path.GetFileName(file) + " is in a different plugins folder. Move that duplicate aside first:\r\n" + file);
        }
    }

    internal static InstallResult Install(string gameFolder, Action<string> progress, string backupParent = null, string savesOverride = null, bool checkProcess = true, Action<int> testAfterWrite = null)
    {
        string game = Path.GetFullPath(gameFolder.Trim().Trim('"')).TrimEnd('\\');
        BundleInfo info = ReadInfo();
        progress("Checking the game and bundled files...");
        if (checkProcess && Process.GetProcessesByName("Cult Of The Lamb").Length != 0) throw new InvalidOperationException("Close Cult of the Lamb, then click Install again.");
        CheckGame(game, info);
        VerifyPackage(info);
        if (new DirectoryInfo(game).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new InvalidOperationException("Choose the game's actual folder instead of a folder link.");
        foreach (BundleFile file in info.Files) CheckParents(game, Target(game, file.Path));
        string configPath = Target(game, @"BepInEx/config/BepInEx.cfg");
        CheckParents(game, configPath);
        string config = MergeConfig(File.Exists(configPath) ? File.ReadAllText(configPath) : "");
        string executableHash = Hash(Path.Combine(game, Executable));
        string parent = backupParent ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlockCoopSetup", "Backups");
        string backup = Path.Combine(parent, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        string ownershipPath = Target(game, OwnershipName);
        CheckParents(game, ownershipPath);
        Ownership ownership = ReadOwnership(game);
        bool sameProfile = ownership?.Profile == ProfileId;
        Directory.CreateDirectory(backup);
        string saves = savesOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow\Massive Monster\Cult Of The Lamb\saves");
        progress("Backing up saves and existing mod files...");
        int saveCount = BackupTree(saves, Path.Combine(backup, "saves"));
        var targets = info.Files.Select(file => new Change { Relative = file.Path, File = Target(game, file.Path), Existed = File.Exists(Target(game, file.Path)) }).ToList();
        foreach (string legacy in LegacyPlugins)
        {
            string path = Target(game, legacy); CheckParents(game, path);
            if (File.Exists(path) || (sameProfile && ownership.Entries.Any(entry => entry.Path == legacy && entry.Removed))) targets.Add(new Change { Relative = legacy, File = path, Existed = File.Exists(path), Remove = true });
        }
        targets.Add(new Change { Relative = "BepInEx/config/BepInEx.cfg", File = configPath, Existed = File.Exists(configPath) });
        targets.Add(new Change { Relative = OwnershipName, File = ownershipPath, Existed = File.Exists(ownershipPath) });
        foreach (Change change in targets)
        {
            if (Directory.Exists(change.File)) throw new IOException("A folder is blocking the file: " + change.Relative);
            if (change.Existed) CopyVerified(change.File, Target(Path.Combine(backup, "existing-files"), change.Relative));
        }
        var written = new List<Change>();
        try
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FlockSetup.Payload.zip"))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                int count = 0;
                foreach (BundleFile file in info.Files)
                {
                    Change change = targets[count];
                    Directory.CreateDirectory(Path.GetDirectoryName(change.File));
                    written.Add(change);
                    using (Stream source = zip.GetEntry(file.Path).Open())
                    using (Stream destination = new FileStream(change.File, FileMode.Create, FileAccess.Write, FileShare.None)) source.CopyTo(destination);
                    if (!string.Equals(Hash(change.File), file.SHA256, StringComparison.OrdinalIgnoreCase)) throw new IOException("Installed file verification failed: " + file.Path);
                    ++count;
                    if (testAfterWrite != null) testAfterWrite(count);
                    if (count % 10 == 0 || count == info.Files.Count) progress("Installing mods: " + count + " / " + info.Files.Count + " files verified");
                }
            }
            int disabledCount = 0;
            foreach (Change legacy in targets.Where(change => change.Remove))
            {
                written.Add(legacy);
                if (File.Exists(legacy.File)) File.Delete(legacy.File);
                progress("Disabled conflicting multiplayer plugin: " + Path.GetFileName(legacy.File));
                testAfterWrite?.Invoke(info.Files.Count + ++disabledCount);
            }
            Change configChange = targets[targets.Count - 2];
            Directory.CreateDirectory(Path.GetDirectoryName(configPath));
            written.Add(configChange);
            File.WriteAllText(configPath, config, new UTF8Encoding(false));
            if (!File.ReadAllText(configPath).Contains("HideManagerGameObject = true")) throw new IOException("The startup fix could not be saved.");
            if (Hash(Path.Combine(game, Executable)) != executableHash) throw new IOException("The game executable changed during installation.");
            if (Machine(Path.Combine(game, "winhttp.dll")) != 0x8664) throw new IOException("The installed mod loader is not x64.");
            var owned = new Ownership { GameFolder = game, Profile = ProfileId, Entries = new List<OwnedFile>(), PreviousRecordFile = sameProfile ? ownership.PreviousRecordFile : File.Exists(ownershipPath) ? Target(Path.Combine(backup, "existing-files"), OwnershipName) : null, PreviousRecordSHA256 = sameProfile ? ownership.PreviousRecordSHA256 : File.Exists(ownershipPath) ? Hash(ownershipPath) : null };
            foreach (Change change in targets.Where(item => item.Relative != OwnershipName))
            {
                var previous = sameProfile ? ownership.Entries.FirstOrDefault(item => item.Path == change.Relative) : null;
                owned.Entries.Add(new OwnedFile { Path = change.Relative, Removed = change.Remove, InstalledSHA256 = change.Remove ? null : Hash(change.File), PreviousFile = previous != null ? previous.PreviousFile : change.Existed ? Target(Path.Combine(backup, "existing-files"), change.Relative) : null, PreviousSHA256 = previous != null ? previous.PreviousSHA256 : change.Existed ? Hash(Target(Path.Combine(backup, "existing-files"), change.Relative)) : null });
            }
            written.Add(targets[targets.Count - 1]);
            File.WriteAllText(ownershipPath, Json.Serialize(owned), new UTF8Encoding(false));
        }
        catch (Exception original)
        {
            var rollbackErrors = new List<string>();
            for (int index = written.Count - 1; index >= 0; --index)
            {
                Change change = written[index];
                try
                {
                    if (change.Existed) CopyVerified(Target(Path.Combine(backup, "existing-files"), change.Relative), change.File);
                    else if (File.Exists(change.File)) File.Delete(change.File);
                }
                catch (Exception error) { rollbackErrors.Add(change.Relative + ": " + error.Message); }
            }
            if (rollbackErrors.Count > 0) throw new IOException(original.Message + "\r\nSome files could not be restored. Backup: " + backup + "\r\n" + string.Join("\r\n", rollbackErrors), original);
            throw;
        }
        var result = new InstallResult { GameFolder = game, BackupFolder = backup, FilesInstalled = targets.Count, SaveFilesBackedUp = saveCount };
        File.WriteAllText(Path.Combine(backup, "installation-receipt.json"), Json.Serialize(new { InstalledUtc = DateTime.UtcNow.ToString("o"), Result = result, Files = info.Files, Experimental = true, MultiplayerValidated = false }), Encoding.UTF8);
        progress("Installed successfully. Launch the game through Steam.");
        return result;
    }

    private static void CheckParents(string root, string file)
    {
        if (File.Exists(file) && (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0) throw new IOException("A linked file blocks installation: " + file);
        string current = Path.GetDirectoryName(file);
        while (current != null && !string.Equals(current, root, StringComparison.OrdinalIgnoreCase))
        {
            if (Directory.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("A linked folder blocks installation: " + current);
            current = Path.GetDirectoryName(current);
        }
    }
    private static void CopyVerified(string source, string destination)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        File.Copy(source, destination, true);
        if (Hash(source) != Hash(destination)) throw new IOException("Backup verification failed: " + Path.GetFileName(source));
    }
    private static int BackupTree(string source, string destination)
    {
        if (!Directory.Exists(source)) return 0;
        int count = 0;
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = file.Substring(source.TrimEnd('\\').Length + 1);
            CopyVerified(file, Target(destination, relative));
            ++count;
        }
        return count;
    }
    private sealed class Change { internal string Relative, File; internal bool Existed, Remove; }
}
