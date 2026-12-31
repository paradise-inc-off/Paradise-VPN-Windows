using System.Text.Json.Nodes;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Vpn;

static class ProfilePreservationChecks
{
    private const string Catalog = """
    [
      {
        "remarks": "Germany DE",
        "dns": {
          "tag": "dns_q",
          "queryStrategy": "UseIPv4",
          "servers": [
            "1.1.1.1",
            { "address": "https://dns.google/dns-query", "domains": ["example.com"] }
          ]
        },
        "inbounds": [
          {
            "tag": "in",
            "protocol": "socks",
            "port": 1080,
            "sniffing": { "enabled": true, "destOverride": ["http", "tls"] }
          }
        ],
        "outbounds": [
          { "tag": "proxy", "protocol": "vless", "settings": { "vnext": [{ "address": "de.example", "port": 443, "users": [{ "id": "de-user" }] }] } },
          { "tag": "direct", "protocol": "vless", "settings": { "vnext": [{ "address": "other.example", "port": 443, "users": [{ "id": "other-user" }] }] } },
          { "tag": "freedom-exit", "protocol": "freedom" },
          { "tag": "dns-out", "protocol": "dns" }
        ],
        "routing": {
          "domainStrategy": "IPIfNonMatch",
          "balancers": [
            { "tag": "bal", "selector": ["proxy"], "strategy": { "type": "random" }, "fallbackTag": "proxy" }
          ],
          "rules": [
            { "type": "field", "port": "53", "network": "tcp,udp", "outboundTag": "dns-out" },
            { "type": "field", "inboundTag": ["dns_q"], "balancerTag": "bal" },
            { "type": "field", "network": "tcp,udp", "balancerTag": "bal" }
          ]
        },
        "observatory": { "subjectSelector": ["proxy"], "probeUrl": "https://example.com/probe", "probeInterval": "10s" },
        "policy": { "levels": { "0": { "connIdle": 30 } } }
      },
      {
        "remarks": "Auto",
        "dns": { "tag": "dns_q", "queryStrategy": "UseIP", "servers": ["9.9.9.9"] },
        "inbounds": [
          { "tag": "auto-in", "protocol": "socks", "port": 1080, "sniffing": { "enabled": true, "destOverride": ["tls"] } }
        ],
        "outbounds": [
          { "tag": "auto-proxy", "protocol": "vless", "settings": { "vnext": [{ "address": "auto.example", "port": 443, "users": [{ "id": "auto-user" }] }] } },
          { "tag": "freedom-exit", "protocol": "freedom" },
          { "tag": "dns-out", "protocol": "dns" }
        ],
        "routing": {
          "domainStrategy": "AsIs",
          "balancers": [
            { "tag": "auto-bal", "selector": ["auto-proxy"], "strategy": { "type": "random" }, "fallbackTag": "auto-proxy" }
          ],
          "rules": [
            { "type": "field", "port": 53, "network": "tcp,udp", "outboundTag": "dns-out" },
            { "type": "field", "inboundTag": ["dns_q"], "balancerTag": "auto-bal" },
            { "type": "field", "network": "tcp,udp", "balancerTag": "auto-bal" }
          ]
        }
      }
    ]
    """;

    public static void Run(Action<bool, string> check)
    {
        var builder = new XrayConfigBuilder();
        var locations = builder.ParseLocations(Catalog);
        var germany = locations.Single(location => location.Name == "Germany DE");
        var auto = locations.Single(location => location.Name == "Auto");
        check(!germany.IsAutomatic && germany.CountryCode == "DE", "A balancer does not make a manual location Auto when a named Auto profile exists");
        check(auto.IsAutomatic && auto.CountryCode == "AUTO", "A profile whose name contains auto is Auto");

        var ambiguous = builder.ParseLocations("""
        [
          {"remarks":"Auto","dns":{"servers":["1.1.1.1"]},"outbounds":[{"tag":"a","protocol":"vless","settings":{"vnext":[{"address":"a.example","port":1,"users":[{"id":"a"}]}]}}]},
          {"remarks":"Auto NL","dns":{"servers":["1.1.1.1"]},"outbounds":[{"tag":"b","protocol":"vless","settings":{"vnext":[{"address":"b.example","port":1,"users":[{"id":"b"}]}]}}]}
        ]
        """);
        check(ambiguous.Count == 2 && ambiguous.All(location => location.IsAutomatic), "Every profile whose name contains auto is Auto");
        var generic = builder.ParseLocations("""
        [
          {"remarks":"Paradise","dns":{"servers":["1.1.1.1"]},"outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[{"address":"de.example","port":443,"users":[{"id":"u"}]}]}}],"routing":{"balancers":[{"tag":"Balancer","selector":["proxy"]}]}}
        ]
        """);
        check(generic.Single().IsAutomatic, "Without an auto name, the first balancer profile is Auto");

        var original = JsonNode.Parse(Catalog)!.AsArray();
        var germanyProfile = original[0]!.AsObject();
        var withMetadata = germanyProfile.DeepClone().AsObject();
        withMetadata["meta"] = new JsonObject { ["script"] = "provider metadata only" };
        var metadataJson = withMetadata.ToJsonString();
        var metadataLocation = builder.ParseLocations(metadataJson).Single();
        check(metadataLocation.Id == germany.Id, "Provider metadata does not affect location identity");
        var metadataConfig = builder.Build(metadataJson, metadataLocation);
        check(!JsonNode.Parse(metadataConfig)!.AsObject().ContainsKey("meta"),
            "Provider metadata is not passed to Xray");
        XrayConfigPolicy.ValidateTunnel(metadataConfig);
        withMetadata["routing"]!["script"] = "unsafe routing option";
        ExpectFailure(check, () => builder.ParseLocations(withMetadata.ToJsonString()),
            "Routing scripts are still rejected when provider metadata is present");
        var autoProfile = original[1]!.AsObject();
        var builtGermany = JsonNode.Parse(builder.Build(Catalog, germany))!.AsObject();
        var builtAuto = JsonNode.Parse(builder.Build(Catalog, auto))!.AsObject();

        var tlsCatalog = Catalog.Replace("\"tag\": \"proxy\", \"protocol\": \"vless\",",
            "\"tag\": \"proxy\", \"protocol\": \"vless\", \"streamSettings\": {\"security\":\"tls\"},");
        var tlsLocation = builder.ParseLocations(tlsCatalog).Single(location => location.Name == germany.Name);
        var fragment = FragmentationOptions.Create(true, "1-3", "100-200", "10-20");
        var generated = JsonNode.Parse(builder.Build(tlsCatalog, tlsLocation, DnsProfile.Automatic,
            ApplicationRoutingMode.DirectBlockList, null, fragmentation: fragment))!;
        var mask = generated["outbounds"]![0]!["streamSettings"]!["finalmask"]!["tcp"]![0]!;
        check(mask["type"]!.GetValue<string>() == "fragment" &&
            mask["settings"]!["packets"]!.GetValue<string>() == "1-3" &&
            JsonNode.DeepEquals(generated["routing"], builtGermany["routing"]) &&
            FragmentationOptions.Create(true, "tlshello", "0-200", "10-20") is null,
            "Fragmentation applies to a compatible outbound with original provider routing");

        check(XrayConfigBuilder.UsesBalancer(builtGermany.ToJsonString()) && !XrayConfigBuilder.UsesBalancer("{}"),
            "Provider balancers are detected independently of the profile name");

        foreach (var (location, baseline) in new[] { (germany, builtGermany), (auto, builtAuto) })
        {
            var filtered = JsonNode.Parse(builder.Build(Catalog, location, DnsProfile.Automatic,
                ApplicationRoutingMode.DirectBlockList, null, blockAdsAndTrackers: true))!.AsObject();
            var routing = filtered["routing"]!.AsObject();
            var rules = routing["rules"]!.AsArray();
            var block = filtered["outbounds"]!.AsArray().Last()!;
            check(rules[0]!["domain"]![0]!.GetValue<string>() == "geosite:category-ads-all" &&
                JsonNode.DeepEquals(rules[0]!["outboundTag"], block["tag"]) &&
                block["protocol"]!.GetValue<string>() == "blackhole", "Ad rule routes to blackhole");
            check(JsonNode.DeepEquals(filtered["dns"], baseline["dns"]) &&
                JsonNode.DeepEquals(routing["balancers"], baseline["routing"]!["balancers"]) &&
                rules.Skip(1).Zip(baseline["routing"]!["rules"]!.AsArray(), JsonNode.DeepEquals).All(match => match) &&
                rules.Count == baseline["routing"]!["rules"]!.AsArray().Count + 1,
                "Ad blocking preserves provider DNS, balancers and rule order");
        }

        check(JsonNode.DeepEquals(builtGermany["dns"], germanyProfile["dns"]), "Germany keeps its dns object, including string and object servers");
        check(JsonNode.DeepEquals(builtAuto["dns"], autoProfile["dns"]), "Auto keeps its own dns object and queryStrategy");
        check(!builtGermany.ToJsonString().Contains("auto-user") && !builtGermany.ToJsonString().Contains("9.9.9.9"), "Building Germany does not take Auto's outbound or DNS");
        check(!builtAuto.ToJsonString().Contains("de-user") && !builtAuto.ToJsonString().Contains("dns.google"), "Building Auto does not take Germany's outbound or DNS");
        check(JsonNode.DeepEquals(builtGermany["outbounds"], germanyProfile["outbounds"]), "Outbounds stay on the selected profile");
        check(JsonNode.DeepEquals(builtGermany["routing"], germanyProfile["routing"]), "Routing, balancer, and strategy stay unchanged without an overlay");
        check(JsonNode.DeepEquals(builtGermany["observatory"], germanyProfile["observatory"]), "Observatory stays on the profile");
        check(JsonNode.DeepEquals(builtGermany["policy"], germanyProfile["policy"]), "Policy stays on the profile");
        check(builtGermany["dns"]!["queryStrategy"]!.GetValue<string>() == "UseIPv4", "UseIPv4 is preserved when the profile has it");
        check(builtAuto["dns"]!["queryStrategy"]!.GetValue<string>() == "UseIP", "A different queryStrategy is not replaced with UseIPv4");

        var inbound = builtGermany["inbounds"]![0]!.AsObject();
        check(inbound["tag"]!.GetValue<string>() == "in", "The inbound tag is preserved");
        check(JsonNode.DeepEquals(inbound["sniffing"], germanyProfile["inbounds"]![0]!["sniffing"]), "Sniffing is preserved");
        AssertTunDelivery(check, inbound["settings"]!.AsObject(), "Germany", "1.1.1.1");
        AssertTunDelivery(check, builtAuto["inbounds"]![0]!["settings"]!.AsObject(), "Auto", "9.9.9.9");

        var withoutStrategy = germanyProfile.DeepClone().AsObject();
        withoutStrategy["dns"]!.AsObject().Remove("queryStrategy");
        withoutStrategy["remarks"] = "Plain";
        var plainJson = new JsonArray(withoutStrategy).ToJsonString();
        var plain = builder.ParseLocations(plainJson).Single();
        var builtPlain = JsonNode.Parse(builder.Build(plainJson, plain))!.AsObject();
        check(!builtPlain["dns"]!.AsObject().ContainsKey("queryStrategy"), "A missing queryStrategy is not invented");
        check(JsonNode.DeepEquals(builtPlain["dns"]!["servers"], germanyProfile["dns"]!["servers"]), "dns.servers stay on the profile when queryStrategy is absent");

        var ipv6 = germanyProfile.DeepClone().AsObject();
        ipv6["inbounds"]![0]!["protocol"] = "tun";
        ipv6["inbounds"]![0]!["settings"] = JsonNode.Parse("""
        {"gateway":["10.1.0.1/16","fc00::1/64"],"dns":["192.0.2.53","2001:4860:4860::8888"],"autoSystemRoutingTable":["0.0.0.0/0","::/0"]}
        """);
        var ipv6Json = new JsonArray(ipv6).ToJsonString();
        var ipv6Location = builder.ParseLocations(ipv6Json).Single();
        var builtIpv6 = JsonNode.Parse(builder.Build(ipv6Json, ipv6Location))!.AsObject();
        XrayConfigPolicy.ValidateTunnel(builtIpv6.ToJsonString());
        check(true, "Generated TUN configuration passes validation at the helper boundary");
        var ipv6Settings = builtIpv6["inbounds"]![0]!["settings"]!.AsObject();
        AssertTunDelivery(check, ipv6Settings, "profile that arrived with IPv6 TUN fields", "1.1.1.1");
        check(!builtIpv6.ToJsonString().Contains("::") && !ipv6Settings.ToJsonString().Contains("192.0.2.53"), "An IPv6 gateway, ::/0, and a public TUN resolver are not kept");
        check(JsonNode.DeepEquals(builtIpv6["dns"], germanyProfile["dns"]), "Replacing TUN delivery fields does not change profile dns");
        check(!builtIpv6.ToJsonString().Contains("DisabledComponents"), "Windows IPv6 is not disabled");

        var applicationPath = OperatingSystem.IsWindows()
            ? @"C:\Windows\System32\notepad.exe"
            : "/opt/example/notepad.exe";
        var overlayJson = builder.Build(Catalog, germany, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, [applicationPath]);
        var overlay = JsonNode.Parse(overlayJson)!.AsObject();
        var processRule = overlay["routing"]!["rules"]!.AsArray().OfType<JsonObject>().Single(rule => rule["process"] is not null);
        check(processRule["outboundTag"]!.GetValue<string>() == "freedom-exit", "The freedom outbound is chosen by protocol, not by the tag direct");
        check(JsonNode.DeepEquals(overlay["outbounds"], germanyProfile["outbounds"]), "An overlay does not retag the proxy named direct");
        check(JsonNode.DeepEquals(overlay["dns"], germanyProfile["dns"]), "An overlay does not change profile dns");

        ExpectFailure(check, () => builder.Build(Catalog, germany, DnsProfile.Google), "A DNS provider override is rejected");
        var noDnsRoute = germanyProfile.DeepClone().AsObject();
        noDnsRoute["routing"]!["rules"]!.AsArray().RemoveAt(0);
        var noDnsJson = new JsonArray(noDnsRoute).ToJsonString();
        var noDns = builder.ParseLocations(noDnsJson).Single();
        var builtWithoutPort53 = JsonNode.Parse(builder.Build(noDnsJson, noDns))!.AsObject();
        check(JsonNode.DeepEquals(builtWithoutPort53["routing"], noDnsRoute["routing"]), "A profile without a port 53 rule keeps its server routing");
        check(JsonNode.DeepEquals(builtWithoutPort53["dns"], noDnsRoute["dns"]), "A profile without a port 53 rule keeps its dns object");
        var twoFreedom = germanyProfile.DeepClone().AsObject();
        twoFreedom["outbounds"]!.AsArray().Add(JsonNode.Parse("""{"tag":"freedom-2","protocol":"freedom"}""")!);
        var twoFreedomJson = new JsonArray(twoFreedom).ToJsonString();
        var twoFreedomLocation = builder.ParseLocations(twoFreedomJson).Single();
        var builtTwoFreedom = JsonNode.Parse(builder.Build(twoFreedomJson, twoFreedomLocation, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, [applicationPath]))!.AsObject();
        check(builtTwoFreedom["routing"]!["rules"]!.AsArray().OfType<JsonObject>().Single(rule => rule["process"] is not null)["outboundTag"]!.GetValue<string>() == "freedom-exit", "The first freedom outbound is used when several exist");

        var whitelist = JsonNode.Parse(builder.Build(Catalog, germany, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, null, null, VpnConnectionMode.Tun, true, true, ["example.org"]))!.AsObject();
        var whitelistRules = whitelist["routing"]!["rules"]!.AsArray();
        check(whitelistRules.Count == 4 &&
            JsonNode.DeepEquals(whitelistRules[0], germanyProfile["routing"]!["rules"]![0]) &&
            JsonNode.DeepEquals(whitelistRules[1], germanyProfile["routing"]!["rules"]![1]),
            "A domain allow-list preserves the provider DNS routes");
        check(whitelistRules[2]!["balancerTag"]!.GetValue<string>() == "bal", "A domain allow-list sends the domains through the profile balancer");
        check(whitelistRules[3]!["outboundTag"]!.GetValue<string>() == "freedom-exit", "A domain allow-list sends the remaining traffic through freedom");
        check(JsonNode.DeepEquals(whitelist["dns"], germanyProfile["dns"]), "Domain routing leaves the profile dns object unchanged");

        var bypass = JsonNode.Parse(builder.Build(Catalog, germany, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, null, null, VpnConnectionMode.Tun, true, false, ["example.org"]))!.AsObject();
        check(bypass["routing"]!["rules"]![2]!["outboundTag"]!.GetValue<string>() == "freedom-exit", "A domain bypass uses the freedom outbound");
        check(bypass["routing"]!["rules"]!.AsArray().Count == germanyProfile["routing"]!["rules"]!.AsArray().Count + 1, "A domain bypass keeps the server rules");

        var directNamedProxy = germanyProfile.DeepClone().AsObject();
        directNamedProxy["outbounds"]!.AsArray().RemoveAt(2);
        var directNamedJson = new JsonArray(directNamedProxy).ToJsonString();
        var directNamed = builder.ParseLocations(directNamedJson).Single();
        var builtDirectNamed = JsonNode.Parse(builder.Build(directNamedJson, directNamed, DnsProfile.Automatic, ApplicationRoutingMode.DirectBlockList, null, null, VpnConnectionMode.Tun, true, false, ["example.org"]))!.AsObject();
        check(builtDirectNamed["outbounds"]!.AsArray()[1]!["protocol"]!.GetValue<string>() == "vless", "A proxy tagged direct stays a proxy");
        check(builtDirectNamed["routing"]!["rules"]![2]!["outboundTag"]!.GetValue<string>() == "paradise-direct-1", "A missing freedom outbound is created with a free tag");

        var missingDns = germanyProfile.DeepClone().AsObject();
        missingDns.Remove("dns");
        var missingDnsJson = new JsonArray(missingDns).ToJsonString();
        var missingDnsLocation = builder.ParseLocations(missingDnsJson).Single();
        ExpectFailure(check, () => builder.Build(missingDnsJson, missingDnsLocation), "A profile without IPv4 DNS is rejected");

        var unmatched = """
        {"remarks":"Auto","dns":{"servers":["1.1.1.1"]},"outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[{"address":"a.example","port":1,"users":[{"id":"a"}]}]}},{"tag":"whitelist","protocol":"vless","settings":{"vnext":[{"address":"b.example","port":1,"users":[{"id":"b"}]}]}}],"routing":{"balancers":[{"selector":["proxy-6"],"fallbackTag":"missing"}]}}
        """;
        var unmatchedLocation = builder.ParseLocations(unmatched).Single();
        ExpectFailure(check, () => builder.Build(unmatched, unmatchedLocation), "Auto without a matching selector or fallback outbound is rejected");
        var fallback = """
        {"remarks":"Auto","dns":{"servers":["1.1.1.1"]},"outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[{"address":"a.example","port":1,"users":[{"id":"a"}]}]}},{"tag":"whitelist","protocol":"vless","settings":{"vnext":[{"address":"b.example","port":1,"users":[{"id":"b"}]}]}}],"routing":{"balancers":[{"selector":["proxy-6"],"fallbackTag":"whitelist"}]}}
        """;
        var fallbackLocation = builder.ParseLocations(fallback).Single();
        var builtFallback = JsonNode.Parse(builder.Build(fallback, fallbackLocation))!.AsObject();
        check(builtFallback["routing"]!["balancers"]!.AsArray().Count == 1, "Auto keeps a balancer whose selector falls back to an existing outbound");
    }

    private static void AssertTunDelivery(Action<bool, string> check, JsonObject settings, string name, params string[] requiredDns)
    {
        var gateway = settings["gateway"]![0]!.GetValue<string>();
        var slash = gateway.IndexOf('/');
        var address = slash < 0 ? gateway : gateway[..slash];
        var dns = settings["dns"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        check(slash > 0 && gateway.EndsWith("/30", StringComparison.Ordinal) && !gateway.Contains(':'), $"{name}: gateway is an IPv4 /30");
        check(requiredDns.All(dns.Contains) && !dns.Contains(address), $"{name}: interface DNS comes from the profile and the TUN gateway is not a resolver");
        check(dns.All(item => System.Net.IPAddress.TryParse(item, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork), $"{name}: interface DNS is IPv4");
        var routes = settings["autoSystemRoutingTable"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        check(routes.SequenceEqual(["0.0.0.0/0"]), $"{name}: the session route is 0.0.0.0/0 and not ::/0");
        var leaks = settings["autoSystemWfpBlockLeak"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
        check(leaks.SequenceEqual(["dns", "misconfigtun"]), $"{name}: IPv6 bypass uses misconfigtun without a global IPv6 disable");
        check(!HasColonValue(settings), $"{name}: TUN settings contain no IPv6 literal");
    }

    private static bool HasColonValue(JsonNode? node) => node switch
    {
        JsonObject obj => obj.Any(pair => HasColonValue(pair.Value)),
        JsonArray array => array.Any(HasColonValue),
        JsonValue value when value.TryGetValue<string>(out var text) => text.Contains(':'),
        _ => false
    };

    private static void ExpectFailure(Action<bool, string> check, Action action, string message)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
            check(true, message);
            return;
        }
        check(false, message);
    }
}
