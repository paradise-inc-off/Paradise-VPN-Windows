using System.Net.Http.Headers;
using System.Text.Json;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Networking;

namespace ParadiseVPN.Core.Services;

public sealed class AppUpdateService
{
    private const string Repo = "paradise-inc-off/Paradise-VPN-Windows";
    private const string ReleaseApiUrl = $"https://api.github.com/repos/{Repo}/releases/latest";
    public const string ReleasesPageUrl = $"https://github.com/{Repo}/releases";

    private readonly HttpClient _httpClient;

    public AppUpdateService(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? BoundedHttp.Create(TimeSpan.FromSeconds(15));
    }

    public async Task<AppUpdateInfo> CheckForUpdateAsync(string currentVersionString, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseApiUrl);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue(new ProductHeaderValue("ParadiseVPN-Windows")));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await BoundedHttp.ReadAsync(response.Content, 2 * 1024 * 1024, cancellationToken));
        var release = payload.RootElement;
        var tag = Text(release, "tag_name");
        if (ParseVersion(currentVersionString) is not { } current || ParseVersion(tag) is not { } latest)
            throw new InvalidDataException("Invalid Windows release version.");

        var releaseUrl = Text(release, "html_url");
        var installUrl = "";
        if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            installUrl = assets.EnumerateArray()
                .Select(asset => (Priority: AssetPriority(Text(asset, "name")), Url: Text(asset, "browser_download_url")))
                .Where(asset => asset.Priority > 0 && IsReleaseUrl(asset.Url, "/download/"))
                .OrderByDescending(asset => asset.Priority)
                .Select(asset => asset.Url)
                .FirstOrDefault() ?? "";
        }

        return new AppUpdateInfo
        {
            HasUpdate = latest > current,
            CurrentVersion = currentVersionString,
            LatestVersion = tag,
            ReleaseTitle = Text(release, "name"),
            ReleaseNotes = Text(release, "body"),
            DownloadUrl = installUrl,
            HtmlUrl = IsReleaseUrl(releaseUrl, "/tag/") ? releaseUrl : ReleasesPageUrl,
            PublishedAt = release.TryGetProperty("published_at", out var published)
                && published.TryGetDateTimeOffset(out var date) ? date : null,
        };
    }

    private static string Text(JsonElement entry, string name) =>
        entry.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";

    private static Version? ParseVersion(string raw)
    {
        var version = raw.Trim().TrimStart('v', 'V').Split('+', 2)[0];
        if (!Version.TryParse(version, out var result)) return null;
        return new Version(result.Major, result.Minor, Math.Max(0, result.Build), Math.Max(0, result.Revision));
    }

    private static bool IsReleaseUrl(string url, string path) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" && uri.IsDefaultPort &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) &&
        uri.AbsolutePath.StartsWith($"/{Repo}/releases{path}", StringComparison.OrdinalIgnoreCase);

    private static int AssetPriority(string name)
    {
        name = name.ToLowerInvariant();
        if (!name.StartsWith("paradisevpn") || name.Contains("arm") || (name.Contains("x86") && !name.Contains("x86_64")) ||
            name.Contains("debug") || name.Contains("symbols"))
            return 0;

        if (name.Contains("setup") && name.EndsWith(".exe")) return 3;
        if (name.EndsWith(".msix")) return 2;
        return name.EndsWith(".zip") ? 1 : 0;
    }
}
