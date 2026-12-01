using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using ParadiseVPN.Core.Services;
using ParadiseVPN.Core.Vpn;

internal static class SecurityChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        foreach (var json in new[]
        {
            """{"outbounds":[{"protocol":"vless"}],"routing":{"script":"disabled"}}""",
            """{"outbounds":[{"protocol":"vless","streamSettings":{"tlsSettings":{"AllowInsecure":true}}}]}""",
            """{"outbounds":[{"protocol":"vless"}],"log":{"Error":"should-not-be-written.log"}}""",
            """{"outbounds":[{"protocol":"vless"}],"reverse":{}}"""
        })
        {
            try { XrayConfigPolicy.ValidateProfile(JsonNode.Parse(json)!.AsObject()); }
            catch (InvalidOperationException)
            {
                check(true, "Unsafe remote Xray option rejected");
                continue;
            }
            check(false, "Unsafe remote Xray option accepted");
        }

        using var buffer = new MemoryStream(Encoding.UTF8.GetBytes("one\r\ntwo\n12345\n"));
        using var reader = new StreamReader(buffer);
        var messages = new TunnelMessageReader(reader, 4);
        check(await messages.ReadAsync() == "one" && await messages.ReadAsync() == "two",
            "Tunnel framing preserves adjacent messages");
        await MustRejectAsync<InvalidDataException>(() => messages.ReadAsync(), "Oversized tunnel frame rejected", check);

        using var http = new HttpClient(new LargeResponse());
        var service = new AppUpdateService(http);
        await MustRejectAsync<HttpRequestException>(() => service.CheckForUpdateAsync("2.0.0"),
            "Oversized GitHub metadata rejected", check);
    }

    private static async Task MustRejectAsync<T>(Func<Task> action, string message, Action<bool, string> check)
        where T : Exception
    {
        try { await action(); }
        catch (T) { check(true, message); return; }
        check(false, message);
    }

    private sealed class LargeResponse : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[2 * 1024 * 1024 + 1])
            });
    }
}
