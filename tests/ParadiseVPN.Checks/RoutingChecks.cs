using System.Net;
using System.Text.Json.Nodes;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Vpn;

static class RoutingChecks
{
    private const string Profile = """
    {
      "remarks":"⭐ Auto [sample]",
      "dns":{"tag":"dns_q","servers":["1.1.1.2"]},
      "inbounds":[{"protocol":"socks","tag":"socks","port":10808},{"protocol":"http","tag":"http","port":10809}],
      "outbounds":[
        {"protocol":"freedom","tag":"direct"},
        {"protocol":"dns","tag":"dns-out"},
        {"protocol":"blackhole","tag":"block"},
        {"protocol":"vless","tag":"proxy-a","settings":{"vnext":[{"address":"primary.example","port":443,"users":[{"id":"00000000-0000-4000-8000-000000000001","encryption":"none"}]}]}},
        {"protocol":"vless","tag":"gemini-a","settings":{"vnext":[{"address":"special.example","port":443,"users":[{"id":"00000000-0000-4000-8000-000000000001","encryption":"none"}]}]}}
      ],
      "routing":{
        "balancers":[{"tag":"GeminiBalancer","selector":["gemini"]},{"tag":"Balancer","selector":["proxy"]}],
        "rules":[
          {"type":"field","inboundTag":["dns_q"],"balancerTag":"Balancer"},
          {"type":"field","port":"53","outboundTag":"dns-out"},
          {"type":"field","protocol":["bittorrent"],"outboundTag":"block"},
          {"type":"field","domain":["domain:google.com","full:other.example"],"balancerTag":"GeminiBalancer"},
          {"type":"field","domain":["domain:ru"],"outboundTag":"direct"},
          {"type":"field","network":"tcp,udp","balancerTag":"Balancer"}
        ]
      }
    }
    """;

    public static async Task RunAsync(Action<bool, string> check)
    {
        var builder = new XrayConfigBuilder();
        var auto = builder.ParseLocations(Profile).Single();
        check(auto.Id == "auto" && auto.DisplayTitle == "Auto" && auto.Note == "sample", "Auto identity and provider description");
        var original = JsonNode.Parse(Profile)!["routing"]!["rules"]!.AsArray();
        var path = OperatingSystem.IsWindows() ? @"C:\Demo, Tools\App;One.exe" : "/opt/Demo, Tools/App;One";
        var apps = Enumerable.Range(0, 40).Select(i => path + i).ToArray();

        foreach (var throughVpn in new[] { true, false })
        foreach (var whitelist in new[] { true, false })
        {
            var mode = throughVpn ? ApplicationRoutingMode.VpnAllowList : ApplicationRoutingMode.DirectBlockList;
            var config = builder.Build(Profile, auto, DnsProfile.Automatic, mode, apps,
                domainRoutingEnabled: true, domainRoutingWhitelist: whitelist, domainRules: ["gemini.google.com"]);
            var rules = JsonNode.Parse(config)!["routing"]!["rules"]!.AsArray();
            check(rules.Take(3).Zip(original.Take(3), JsonNode.DeepEquals).All(match => match),
                "Overlay preserves DNS routing and the provider block");
            var expectedSite = whitelist ? "GeminiBalancer" : "direct";
            check(Target(rules[3]) == expectedSite && (string?)rules[3]!["domain"]![0] == "domain:gemini.google.com",
                "Site rules come first and preserve the specialized exit only for matched domains");
            var appRule = rules.First(rule => rule?["process"] is not null && rule["domain"] is null);
            check(Target(appRule) == (throughVpn ? "Balancer" : "direct") && appRule!["process"]!.AsArray().Count == apps.Length,
                "Application selection keeps every path and respects its mode");
            check(Target(rules.Last()) == (whitelist || throughVpn ? "direct" : "Balancer"), "Mixed lists use the correct fallback");
            var empty = builder.Build(Profile, auto, DnsProfile.Automatic, mode, [],
                domainRoutingEnabled: true, domainRoutingWhitelist: whitelist, domainRules: []);
            check(JsonNode.DeepEquals(original, JsonNode.Parse(empty)!["routing"]!["rules"]), "Empty lists preserve provider rules");
        }

        foreach (var mode in new[] { VpnConnectionMode.Tun, VpnConnectionMode.Proxy })
        {
            var probe = new ConnectivityProbe();
            var config = builder.Build(Profile, auto, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, [],
                connectionMode: mode, domainRoutingEnabled: true, domainRoutingWhitelist: true,
                domainRules: ["example.org"], probe: probe);
            var parsed = JsonNode.Parse(config)!;
            var inbound = parsed["inbounds"]!.AsArray().Last()!;
            var first = parsed["routing"]!["rules"]![0]!;
            check(Target(first) == "Balancer" && JsonNode.DeepEquals(first["inboundTag"], new JsonArray((string?)inbound["tag"])),
                "Health check explicitly uses the main VPN exit even with a whitelist");
            check((string?)inbound["listen"] == "127.0.0.1" &&
                (string?)inbound["settings"]!["users"]![0]!["pass"] is { Length: 64 }, "Health check requires local proxy credentials");
            if (mode == VpnConnectionMode.Tun)
                XrayConfigPolicy.ValidateTunnel(config);
        }

        var manual = JsonNode.Parse(Profile)!;
        manual["remarks"] = "Same";
        manual.AsObject().Remove("routing");
        manual["outbounds"] = new JsonArray(manual["outbounds"]![3]!.DeepClone());
        var firstProfile = manual.ToJsonString();
        var secondProfile = firstProfile.Replace("primary.example", "second.example");
        var locations = builder.ParseLocations($"[{firstProfile},{secondProfile}]").ToArray();
        check(locations.Length == 2 && locations[0].Id != locations[1].Id &&
            builder.ParseLocations(firstProfile.Replace("Same", "Renamed [new note]")).Single().Id == locations[0].Id,
            "Same names do not collide and display changes do not replace the identity");
        check(builder.Build($"[{secondProfile},{firstProfile}]", locations[0]).Contains("primary.example"),
            "Reordering same-name servers does not choose another server");

        using var http = new HttpClient(new StatusFixture());
        check(await ConnectivityProbe.CheckAsync(http, default), "Health check uses the DNS-independent fallback after failed endpoints");
    }

    private static string? Target(JsonNode? rule) => (string?)(rule?["balancerTag"] ?? rule?["outboundTag"]);

    private sealed class StatusFixture : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(new HttpResponseMessage(request.RequestUri!.HostNameType == UriHostNameType.IPv4
                ? HttpStatusCode.OK : HttpStatusCode.BadGateway));
    }
}
