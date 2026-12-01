using System.Net;
using ParadiseVPN.Core.Services;

internal static class UpdateChecks
{
    private const string Url = "https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases";

    public static async Task RunAsync(Action<bool, string> check)
    {
        const string release = """
        {
          "tag_name": "v2.1.0",
          "body": "Release notes",
          "html_url": "https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/tag/v2.1.0",
          "assets": [
            {"name": "ParadiseVPN-Setup-2.1.0-arm64.exe", "browser_download_url": "https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/download/v2.1.0/arm.exe"},
            {"name": "ParadiseVPN-Setup-2.1.0-x64.exe", "browser_download_url": "https://example.test/installer.exe"},
            {"name": "ParadiseVPN-win-x64.zip", "browser_download_url": "https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/download/v2.1.0/portable.zip"},
            {"name": "ParadiseVPN-Setup-2.1.0-x64.exe", "browser_download_url": "https://github.com/paradise-inc-off/Paradise-VPN-Windows/releases/download/v2.1.0/setup.exe"}
          ]
        }
        """;
        var service = Create(release);
        var update = await service.CheckForUpdateAsync("2.0.0");
        check(update.HasUpdate && update.LatestVersion == "v2.1.0" && update.ReleaseNotes == "Release notes",
            "Newer tagged release includes release notes");
        check(update.DownloadUrl == $"{Url}/download/v2.1.0/setup.exe", "Official x64 installer outranks a ZIP, ARM and foreign URL");
        check(!(await service.CheckForUpdateAsync("2.1.0.0")).HasUpdate, "Equal three- and four-part versions do not update");
        check(!(await service.CheckForUpdateAsync("2.2.0")).HasUpdate, "Installed newer version is not downgraded");
        var noAsset = await Create("""{"tag_name":"v2.1.0","html_url":"http://example.test"}""")
            .CheckForUpdateAsync("2.0.0");
        check(noAsset.HasUpdate && noAsset.DownloadUrl == "" && noAsset.HtmlUrl == Url,
            "Missing download falls back to official releases page");
        try
        {
            await Create("{}", HttpStatusCode.ServiceUnavailable).CheckForUpdateAsync("2.0.0");
            check(false, "HTTP failures are reported");
        }
        catch (HttpRequestException) { check(true, "HTTP failures are reported"); }
    }

    private static AppUpdateService Create(string payload, HttpStatusCode code = HttpStatusCode.OK) =>
        new(new HttpClient(new ReleaseResponse(payload, code)));

    private sealed class ReleaseResponse(string payload, HttpStatusCode code) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(payload) });
    }
}
