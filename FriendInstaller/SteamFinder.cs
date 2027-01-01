using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace FlockSetup;

internal static class SteamFinder
{
    internal static List<string> Find()
    {
        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam" })
            foreach (string value in new[] { "SteamPath", "InstallPath" })
                try { Add(roots, Registry.GetValue(key, value, null) as string); } catch { }
        Add(roots, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
        foreach (string root in roots.ToArray())
        {
            foreach (string relative in new[] { @"steamapps\libraryfolders.vdf", @"config\libraryfolders.vdf" })
                try
                {
                    string file = Path.Combine(root, relative);
                    if (File.Exists(file)) foreach (string library in ParseLibraries(File.ReadAllText(file))) Add(roots, library);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }
        return FindInRoots(roots);
    }

    internal static IEnumerable<string> ParseLibraries(string text)
    {
        foreach (Match match in Regex.Matches(text, "\"(?:path|[0-9]+)\"\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase))
        {
            string value = match.Groups[1].Value.Replace(@"\\", @"\").Replace("\\\"", "\"");
            if (Path.IsPathRooted(value)) yield return value;
        }
    }

    internal static List<string> FindInRoots(IEnumerable<string> roots)
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in roots)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Cult of the Lamb" };
            try
            {
                string manifest = Path.Combine(root, @"steamapps\appmanifest_1313140.acf");
                if (File.Exists(manifest))
                {
                    Match match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (match.Success && match.Groups[1].Value.IndexOfAny(new[] { '/', '\\', ':' }) < 0) names.Add(match.Groups[1].Value);
                }
                foreach (string name in names)
                {
                    string candidate = Path.GetFullPath(Path.Combine(root, "steamapps", "common", name));
                    if (File.Exists(Path.Combine(candidate, Installer.Executable))) found.Add(candidate);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
        }
        return found.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void Add(HashSet<string> paths, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try { if (Directory.Exists(path)) paths.Add(Path.GetFullPath(path.Replace('/', '\\'))); } catch { }
    }
}
