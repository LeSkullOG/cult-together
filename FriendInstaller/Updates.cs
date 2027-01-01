using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace FlockSetup;

internal sealed class ReleaseInfo
{
    public string tag_name { get; set; }
    public string html_url { get; set; }
    public bool draft { get; set; }
    public bool prerelease { get; set; }
    public ReleaseAsset[] assets { get; set; }
}
internal sealed class ReleaseAsset
{
    public string name { get; set; }
    public string state { get; set; }
    public string browser_download_url { get; set; }
}
internal sealed class UpdateResult
{
    internal string Message;
    internal string Detail;
    internal string ReleaseUrl;
    internal bool Available;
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
        bool hasInstaller = false;
        foreach (var asset in release.assets ?? new ReleaseAsset[0])
            if (asset != null && asset.name == AssetName && asset.state == "uploaded" && ValidUrl(asset.browser_download_url, "/releases/download/")) hasInstaller = true;
        // Normalize 3-part tags against the 4-part .NET assembly version.
        var normalized = new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
        var baseline = new Version(current.Major, current.Minor, Math.Max(0, current.Build), Math.Max(0, current.Revision));
        if (normalized > baseline && !hasInstaller) return new UpdateResult { Message = "New release is being prepared", Detail = "The Windows installer is not available yet. Try again later." };
        bool available = normalized > baseline;
        return new UpdateResult { Available = available, ReleaseUrl = release.html_url, Message = available ? "Cult Together " + version.ToString() + " is available" : "You're up to date", Detail = available ? "Open the release page to download the new installer." : "Installed setup: " + DisplayVersion + " · Latest release: " + release.tag_name };
    }
    private static bool ValidUrl(string value, string suffix)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host == "github.com" && uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath.StartsWith("/LeSkullOG/cult-together" + suffix, StringComparison.Ordinal) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
    }
}
