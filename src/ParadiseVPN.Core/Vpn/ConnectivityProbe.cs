using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace ParadiseVPN.Core.Vpn;

/// <summary>A loopback-only, authenticated entry point to the current VPN exit.</summary>
public sealed class ConnectivityProbe
{
    internal const string TagPrefix = "paradise-check-";
    internal const string User = "paradise-health";
    private readonly string _password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly int _port = ChoosePort();
    internal string Tag { get; } = TagPrefix + Guid.NewGuid().ToString("N");

    internal JsonObject Inbound() => new()
    {
        ["tag"] = Tag,
        ["protocol"] = "http",
        ["listen"] = "127.0.0.1",
        ["port"] = _port,
        ["settings"] = new JsonObject
        {
            ["allowTransparent"] = false,
            ["users"] = new JsonArray(new JsonObject { ["user"] = User, ["pass"] = _password })
        }
    };

    private static int ChoosePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public async Task<bool> CheckAsync(CancellationToken cancellationToken)
    {
        using var handler = new SocketsHttpHandler
        {
            UseProxy = true,
            Proxy = new WebProxy(new Uri($"http://127.0.0.1:{_port}"))
            {
                Credentials = new NetworkCredential(User, _password)
            },
            AllowAutoRedirect = false,
            UseCookies = false
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        return await CheckAsync(http, cancellationToken);
    }

    internal static async Task<bool> CheckAsync(HttpClient http, CancellationToken cancellationToken)
    {
        foreach (var (url, expected) in new[]
        {
            ("https://cp.cloudflare.com/generate_204", HttpStatusCode.NoContent),
            ("https://www.gstatic.com/generate_204", HttpStatusCode.NoContent),
            ("https://1.1.1.1/cdn-cgi/trace", HttpStatusCode.OK)
        })
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (response.StatusCode == expected) return true;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
            catch (HttpRequestException) { }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return false;
    }
}
