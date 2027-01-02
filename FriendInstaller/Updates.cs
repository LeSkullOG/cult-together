using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace FlockSetup;

internal sealed class ReleaseInfo
{
    public string tag_name { get; set; }
    public string html_url { get; set; }
    public bool draft { get; set; }
    public bool prerelease { get; set; }
    public ReleaseAsset[] assets { get; set; }
    public string body { get; set; }
}
internal sealed class ReleaseAsset
{
    public string name { get; set; }
    public string state { get; set; }
    public string browser_download_url { get; set; }
    public string digest { get; set; }
    public long size { get; set; }
}
internal sealed class UpdateResult
{
    internal string Message;
    internal string Detail;
    internal string ReleaseUrl;
    internal bool Available;
    internal string Notes, Tag, DownloadUrl, Digest;
    internal long Size;
}
internal static class Updates
{
    internal const string Repository = "https://github.com/LeSkullOG/cult-together";
    internal const string Releases = Repository + "/releases";
    internal const string AssetName = "Cult-Together-Setup.exe";
    internal static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;
    internal static string DisplayVersion => Current.ToString(3);
    private static readonly HttpClient Client = CreateClient();
    private static HttpClient CreateClient()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1024 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CultTogether/" + DisplayVersion);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
    internal static async Task<UpdateResult> Check()
    {
        try
        {
            using (var response = await Client.GetAsync("https://api.github.com/repos/LeSkullOG/cult-together/releases/latest"))
            {
                if (response.StatusCode == HttpStatusCode.NotFound) return new UpdateResult { Message = "No release published yet", Detail = "Your bundled installer is still available offline." };
                if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429) return new UpdateResult { Message = "GitHub is limiting requests", Detail = "Try again later, or open the releases page." };
                response.EnsureSuccessStatusCode();
                return Parse(await response.Content.ReadAsStringAsync(), Current);
            }
        }
        catch (Exception error) when (error is HttpRequestException || error is TaskCanceledException || error is IOException || error is ArgumentException || error is InvalidOperationException)
        { return new UpdateResult { Message = "Couldn't check for updates", Detail = "Check your connection and try again. Installation works offline." }; }
    }
    internal static UpdateResult Parse(string json, Version current)
    {
        var release = new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 }.Deserialize<ReleaseInfo>(json);
        if (release == null || release.draft || release.prerelease || !Version.TryParse((release.tag_name ?? "").TrimStart('v'), out var version)) throw new InvalidDataException("Invalid stable release.");
        if (!ValidUrl(release.html_url, "/releases/tag/")) throw new InvalidDataException("Unexpected release location.");
        bool hasInstaller = false; ReleaseAsset installer = null;
        foreach (var asset in release.assets ?? new ReleaseAsset[0])
            if (asset != null && asset.name == AssetName && asset.state == "uploaded" && ValidUrl(asset.browser_download_url, "/releases/download/")) { hasInstaller = true; installer = asset; }
        // Normalize 3-part tags against the 4-part .NET assembly version.
        var normalized = new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        var baseline = new Version(current.Major, current.Minor, Math.Max(0, current.Build), Math.Max(0, current.Revision));
        if (normalized > baseline && !hasInstaller) return new UpdateResult { Message = "New release is being prepared", Detail = "The Windows installer is not available yet. Try again later." };
        bool available = normalized > baseline;
        if (available && !(release.body ?? "").Contains("[profile:cotl-mp-steam]")) return new UpdateResult { Message = "Release uses a different multiplayer profile", Detail = "This local COTL MP Steam build only offers updates marked for its profile.", Notes = release.body ?? "", ReleaseUrl = release.html_url };
        return new UpdateResult { Available = available, ReleaseUrl = release.html_url, Message = available ? "Cult Together " + version.ToString() + " is available" : "You're up to date", Detail = available ? "Download and open the verified installer to update." : "Setup " + DisplayVersion + " · Latest: " + release.tag_name, Notes = release.body ?? "No release notes provided.", Tag = release.tag_name, DownloadUrl = installer?.browser_download_url, Digest = installer?.digest, Size = installer?.size ?? 0 };
    }
    internal static void VerifyDownload(string file, string digest, long size)
    {
        if (!Regex.IsMatch(digest ?? "", "^sha256:[a-fA-F0-9]{64}$") || size <= 0 || size > 100 * 1024 * 1024 || new FileInfo(file).Length != size) throw new InvalidDataException("The update size or checksum is invalid.");
        if (!string.Equals(Installer.Hash(file), digest.Substring(7), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The update download failed verification. Nothing was opened.");
        if (Installer.Machine(file) != 0x8664) throw new InvalidDataException("The update is not a Windows x64 installer.");
    }
    internal static async Task<string> Download(UpdateResult update, IProgress<int> progress, CancellationToken cancellation)
    {
        if (update == null || !update.Available || !Regex.IsMatch(update.Tag ?? "", "^v[0-9]+\\.[0-9]+\\.[0-9]+$") || !ValidUrl(update.DownloadUrl, "/releases/download/" + update.Tag + "/") || !Regex.IsMatch(update.Digest ?? "", "^sha256:[a-fA-F0-9]{64}$") || update.Size <= 0 || update.Size > 100 * 1024 * 1024) throw new InvalidDataException("This release has no verifiable Windows download. Open its release page instead.");
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CultTogether", "Updates", update.Tag, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory); string target = Path.Combine(directory, AssetName); string partial = target + ".part";
        try
        {
            using (var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(3) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("CultTogether/" + DisplayVersion);
                Uri uri = new Uri(update.DownloadUrl);
                for (int hop = 0; ; hop++)
                {
                    using (var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellation))
                    {
                        if ((int)response.StatusCode >= 300 && (int)response.StatusCode < 400)
                        {
                            var next = response.Headers.Location;
                            if (hop >= 5 || next == null) throw new IOException("Too many update redirects.");
                            uri = next.IsAbsoluteUri ? next : new Uri(uri, next);
                            if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 || (uri.Host != "github.com" && uri.Host != "release-assets.githubusercontent.com" && uri.Host != "objects.githubusercontent.com")) throw new IOException("Unexpected update download host.");
                            continue;
                        }
                        response.EnsureSuccessStatusCode();
                        using (var input = await response.Content.ReadAsStreamAsync())
                        using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            var buffer = new byte[81920]; long total = 0; int count;
                            while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancellation)) > 0)
                            {
                                total += count; if (total > update.Size) throw new InvalidDataException("Update is larger than expected.");
                                await output.WriteAsync(buffer, 0, count, cancellation); progress?.Report((int)(total * 100 / update.Size));
                            }
                        }
                        break;
                    }
                }
            }
            VerifyDownload(partial, update.Digest, update.Size);
            File.Move(partial, target); return target;
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
    }
    private static bool ValidUrl(string value, string suffix)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "github.com" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath.StartsWith("/LeSkullOG/cult-together" + suffix, StringComparison.Ordinal) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
    }
}
