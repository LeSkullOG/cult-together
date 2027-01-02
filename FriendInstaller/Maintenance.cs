using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FlockSetup;

internal sealed class OwnedFile
{
    public string Path { get; set; }
    public string InstalledSHA256 { get; set; }
    public string PreviousFile { get; set; }
    public string PreviousSHA256 { get; set; }
    public bool Removed { get; set; }
}
internal sealed class Ownership
{
    public string GameFolder { get; set; }
    public List<OwnedFile> Entries { get; set; }
    public string Profile { get; set; }
    public string PreviousRecordFile { get; set; }
    public string PreviousRecordSHA256 { get; set; }
}
internal sealed class SetupReport
{
    internal bool Compatible;
    internal bool Healthy;
    internal string SetupId;
    internal List<string[]> Rows = new List<string[]>();
    internal string Detail;
}
internal sealed class RemovalResult
{
    internal int Removed, Restored;
    internal List<string> Skipped = new List<string>();
    internal string BackupFolder;
}
internal static partial class Installer
{
    internal const string OwnershipName = ".cult-together-install.json";
    internal static SetupReport Inspect(string gameFolder)
    {
        string game = Path.GetFullPath(gameFolder.Trim().Trim('"')).TrimEnd('\\');
        var info = ReadInfo(); var report = new SetupReport { Compatible = true, Healthy = true, SetupId = info.GameAssemblySHA256.Substring(0, 8) + "-" + (info.SetupFingerprint ?? info.CompanionSHA256).Substring(0, 8) };
        try { CheckGame(game, info); report.Rows.Add(new[] { "Game", info.GameVersion, "Compatible" }); }
        catch (Exception error) when (error is IOException || error is InvalidOperationException || error is UnauthorizedAccessException) { report.Compatible = report.Healthy = false; report.Rows.Add(new[] { "Game", info.GameVersion, "Needs attention" }); report.Detail = error.Message + "\r\n"; }
        string[][] groups = { new[] { "BepInEx", "5.4.23.5 x64", "BepInEx/core/" }, new[] { "COTL API", "0.3.4", "BepInEx/plugins/io.github.xhayper.COTL_API/" }, new[] { "COTL MP Steam", "0.1.0", "BepInEx/plugins/COTL_MP_Steam/" }, new[] { "Menu compatibility", "0.1.1", "BepInEx/plugins/CultTogetherMenuFix/" } };
        foreach (var group in groups)
        {
            int missing = 0, changed = 0;
            foreach (var file in info.Files.Where(f => f.Path.StartsWith(group[2], StringComparison.Ordinal) || (group[0] == "BepInEx" && !f.Path.StartsWith("BepInEx/", StringComparison.Ordinal))))
            {
                string path = Target(game, file.Path); CheckParents(game, path);
                if (!File.Exists(path)) { missing++; report.Detail += "Missing: " + file.Path + "\r\n"; }
                else if (!string.Equals(Hash(path), file.SHA256, StringComparison.OrdinalIgnoreCase)) { changed++; report.Detail += "Different file: " + file.Path + "\r\n"; }
            }
            string state = missing == 0 && changed == 0 ? "OK" : missing + " missing, " + changed + " different";
            if (missing + changed > 0) report.Healthy = false;
            report.Rows.Add(new[] { group[0], group[1], state });
        }
        string config = Target(game, "BepInEx/config/BepInEx.cfg"); CheckParents(game, config);
        bool configured = File.Exists(config) && Regex.IsMatch(File.ReadAllText(config), @"(?mi)^\s*HideManagerGameObject\s*=\s*true\s*$");
        report.Rows.Add(new[] { "Startup setting", "Keep mods loaded", configured ? "OK" : "Needs repair" });
        if (!configured) { report.Healthy = false; report.Detail += "Startup setting is missing or disabled.\r\n"; }
        foreach (string legacy in LegacyPlugins) if (File.Exists(Target(game, legacy))) { report.Healthy = false; report.Rows.Add(new[] { Path.GetFileName(legacy), "Conflicting plugin", "Will disable on install" }); report.Detail += "Install or Repair will back up and disable " + legacy + ".\r\n"; }
        report.Detail += "Setup ID: " + report.SetupId + "\r\nBoth PCs should use the same package and setup ID. This checks files, not live online gameplay.\r\n";
        if (Process.GetProcessesByName("Cult Of The Lamb").Length > 0) report.Detail += "The game is running. Close it before installing, repairing or uninstalling.\r\n";
        return report;
    }
    private static Ownership ReadOwnership(string game)
    {
        string path = Target(game, OwnershipName); CheckParents(game, path);
        if (!File.Exists(path)) return null;
        var record = Json.Deserialize<Ownership>(File.ReadAllText(path));
        if (record?.Entries == null || record.Entries.Count > 1000 || !string.Equals(record.GameFolder, game, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The installation record is invalid. Keep it and its backups for recovery.");
        var allowed = new HashSet<string>(ReadInfo().Files.Select(file => file.Path), StringComparer.OrdinalIgnoreCase) { "BepInEx/config/BepInEx.cfg" };
        foreach (string legacy in LegacyPlugins) allowed.Add(legacy);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in record.Entries)
        {
            if (entry == null || !allowed.Contains(entry.Path) || !seen.Add(entry.Path) || (!entry.Removed && !Regex.IsMatch(entry.InstalledSHA256 ?? "", "^[A-Fa-f0-9]{64}$")) || (entry.Removed && !LegacyPlugins.Contains(entry.Path))) throw new InvalidDataException("Unexpected file in the installation record.");
            Target(game, entry.Path);
            if (entry.PreviousFile != null && !Regex.IsMatch(entry.PreviousSHA256 ?? "", "^[A-Fa-f0-9]{64}$")) throw new InvalidDataException("Invalid original-file backup record.");
        }
        return record;
    }
    internal static RemovalResult Uninstall(string gameFolder, Action<string> progress, string backupParent = null, bool checkProcess = true, Action<int> testAfterChange = null)
    {
        string game = Path.GetFullPath(gameFolder.Trim().Trim('"')).TrimEnd('\\');
        if (checkProcess && Process.GetProcessesByName("Cult Of The Lamb").Length > 0) throw new InvalidOperationException("Close Cult of the Lamb before uninstalling.");
        if (new DirectoryInfo(game).Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Choose the actual game folder.");
        var record = ReadOwnership(game) ?? throw new InvalidOperationException("No installation record was found. Install or repair with this version first. Existing mods will be treated as pre-existing files and restored when uninstalling.");
        if (record.Profile != ProfileId) throw new InvalidOperationException("This record belongs to the older multiplayer setup. Install this profile first, or use the matching older installer to remove it.");
        if (record.PreviousRecordFile != null && (!File.Exists(record.PreviousRecordFile) || !string.Equals(Hash(record.PreviousRecordFile), record.PreviousRecordSHA256, StringComparison.OrdinalIgnoreCase))) throw new IOException("The previous profile record backup is missing or changed. No files were removed.");
        var result = new RemovalResult();
        var multiplayer = record.Entries.FirstOrDefault(entry => entry.Path == "BepInEx/plugins/COTL_MP_Steam/COTL_MP_Steam.dll");
        if (multiplayer != null && record.Entries.Any(entry => entry.Removed))
        {
            string current = Target(game, multiplayer.Path);
            if (File.Exists(current) && !string.Equals(Hash(current), multiplayer.InstalledSHA256, StringComparison.OrdinalIgnoreCase)) throw new IOException("The new multiplayer DLL changed after installation. Repair it before uninstalling so the old multiplayer plugins can be restored without leaving both stacks enabled. No files were removed.");
        }
        var selected = new List<OwnedFile>();
        foreach (var entry in record.Entries)
        {
            string target = Target(game, entry.Path); CheckParents(game, target);
            if (Directory.Exists(target)) throw new IOException("A folder is blocking " + entry.Path);
            if (File.Exists(target) && (entry.Removed || !string.Equals(Hash(target), entry.InstalledSHA256, StringComparison.OrdinalIgnoreCase))) { result.Skipped.Add(entry.Path); continue; }
            if (entry.PreviousFile != null && (!File.Exists(entry.PreviousFile) || !string.Equals(Hash(entry.PreviousFile), entry.PreviousSHA256, StringComparison.OrdinalIgnoreCase))) throw new IOException("The original-file backup is missing or changed: " + entry.Path + ". No files were removed.");
            selected.Add(entry);
        }
        string parent = backupParent ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlockCoopSetup", "Backups");
        result.BackupFolder = Path.Combine(parent, "uninstall-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(result.BackupFolder);
        var existed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in selected)
        {
            string file = Target(game, entry.Path);
            if (File.Exists(file)) { CopyVerified(file, Target(result.BackupFolder, entry.Path)); existed.Add(entry.Path); }
        }
        CopyVerified(Target(game, OwnershipName), Target(result.BackupFolder, OwnershipName));
        var changed = new List<OwnedFile>();
        try
        {
            foreach (var entry in selected)
            {
                string file = Target(game, entry.Path); changed.Add(entry);
                if (entry.PreviousFile != null) { CopyVerified(entry.PreviousFile, file); result.Restored++; }
                else if (File.Exists(file)) { File.Delete(file); result.Removed++; }
                progress("Removing Cult Together changes: " + changed.Count + " / " + selected.Count);
                testAfterChange?.Invoke(changed.Count);
            }
            if (result.Skipped.Count == 0) { if (record.PreviousRecordFile != null) CopyVerified(record.PreviousRecordFile, Target(game, OwnershipName)); else File.Delete(Target(game, OwnershipName)); }
            else { record.Entries = record.Entries.Where(entry => result.Skipped.Contains(entry.Path)).ToList(); File.WriteAllText(Target(game, OwnershipName), Json.Serialize(record), new UTF8Encoding(false)); }
        }
        catch (Exception original)
        {
            var errors = new List<string>();
            foreach (var entry in changed.AsEnumerable().Reverse())
                try { string file = Target(game, entry.Path); if (existed.Contains(entry.Path)) CopyVerified(Target(result.BackupFolder, entry.Path), file); else if (File.Exists(file)) File.Delete(file); } catch (Exception error) { errors.Add(error.Message); }
            try { CopyVerified(Target(result.BackupFolder, OwnershipName), Target(game, OwnershipName)); } catch (Exception error) { errors.Add(error.Message); }
            throw new IOException("Uninstall stopped. " + (errors.Count == 0 ? "Changes were rolled back." : "Recovery backup: " + result.BackupFolder + "\r\n" + string.Join("\r\n", errors)), original);
        }
        return result;
    }
}
