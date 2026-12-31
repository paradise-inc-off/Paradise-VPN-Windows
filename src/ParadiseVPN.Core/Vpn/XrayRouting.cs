using System.Text.Json.Nodes;

namespace ParadiseVPN.Core.Vpn;

public sealed partial class XrayConfigBuilder
{
    private static HashSet<string> Tags(JsonObject root, string protocol) =>
        root["outbounds"]!.AsArray().OfType<JsonObject>()
            .Where(o => Text(o["protocol"]) == protocol)
            .Select(o => Text(o["tag"])).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private static IEnumerable<string> Values(JsonNode? node) =>
        node is JsonArray array ? array.Select(Text).OfType<string>() :
        Text(node) is string value ? [value] : [];

    private static JsonArray Strings(IEnumerable<string> values) =>
        new(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray());

    private static bool IsVpnRoute(JsonObject root, JsonObject rule)
    {
        var proxies = root["outbounds"]!.AsArray().OfType<JsonObject>()
            .Where(o => ProxyProtocols.Contains(Text(o["protocol"]) ?? "")).ToArray();
        if (Text(rule["outboundTag"]) is string tag)
            return proxies.Any(o => Text(o["tag"]) == tag);
        if (Text(rule["balancerTag"]) is not string id) return false;
        var balancer = (root["routing"]?["balancers"] as JsonArray)?.OfType<JsonObject>()
            .FirstOrDefault(b => Text(b["tag"]) == id);
        if (balancer is null) return false;
        var targets = BalancerOutbounds(root, balancer).ToArray();
        return targets.Length > 0 && targets.All(target => ProxyProtocols.Contains(Text(target.Outbound["protocol"]) ?? ""));
    }

    private static IEnumerable<(JsonObject Outbound, bool IsFallback)> BalancerOutbounds(JsonObject root, JsonObject balancer)
    {
        var prefixes = Values(balancer["selector"]).ToArray();
        var fallback = Text(balancer["fallbackTag"]);
        foreach (var outbound in root["outbounds"]!.AsArray().OfType<JsonObject>())
        {
            if (Text(outbound["tag"]) is not string tag) continue;
            if (prefixes.Any(prefix => tag.StartsWith(prefix, StringComparison.Ordinal)))
                yield return (outbound, false);
            else if (tag == fallback)
                yield return (outbound, true);
        }
    }

    private static JsonObject VpnTarget(JsonObject root) =>
        FindVpnTarget(root) ?? throw new InvalidOperationException(L("Не удалось определить основной VPN-маршрут профиля.",
            "Could not identify the profile's default VPN route."));

    private static JsonObject? FindVpnTarget(JsonObject root)
    {
        // A provider can put the specialised balancer first in the array.
        var rules = (root["routing"]?["rules"] as JsonArray)?.OfType<JsonObject>() ?? [];
        foreach (var rule in rules)
        {
            if (rule.Any(p => p.Key is not ("type" or "ruleTag" or "network" or "outboundTag" or "balancerTag")) ||
                Text(rule["network"])?.Replace(" ", "") is not (null or "tcp,udp" or "udp,tcp")) continue;
            if (IsVpnRoute(root, rule))
                return Text(rule["balancerTag"]) is string tag
                    ? new JsonObject { ["balancerTag"] = tag }
                    : new JsonObject { ["outboundTag"] = Text(rule["outboundTag"]) };
        }
        var balancers = root["routing"]?["balancers"] as JsonArray;
        if (balancers is { Count: 1 })
        {
            var target = new JsonObject { ["balancerTag"] = Text(balancers[0]?["tag"]) };
            if (IsVpnRoute(root, target)) return target;
        }
        var proxies = root["outbounds"]!.AsArray().OfType<JsonObject>()
            .Where(o => ProxyProtocols.Contains(Text(o["protocol"]) ?? "")).ToArray();
        if (balancers is not { Count: > 0 } && proxies.Length == 1 &&
            !string.IsNullOrWhiteSpace(Text(proxies[0]["tag"])))
            return new JsonObject { ["outboundTag"] = Text(proxies[0]["tag"]) };
        return null;
    }

    private static JsonArray MergeRoutes(JsonObject root, JsonObject[] existing, string[] processes,
        string[] domains, bool appsThroughVpn, bool sitesThroughVpn)
    {
        var dns = Tags(root, "dns");
        var blocks = Tags(root, "blackhole");
        var dnsSources = new HashSet<string>(StringComparer.Ordinal);
        if (Text(root["dns"]?["tag"]) is string name) dnsSources.Add(name);
        if (root["dns"]?["servers"] is JsonArray servers)
            foreach (var server in servers.OfType<JsonObject>())
                if (Text(server["tag"]) is string tag) dnsSources.Add(tag);

        bool Protected(JsonObject rule) =>
            (Text(rule["outboundTag"]) is string tag && (dns.Contains(tag) || blocks.Contains(tag))) ||
            Values(rule["inboundTag"]).Any(dnsSources.Contains);

        var rules = new JsonArray();
        foreach (var rule in existing.Where(Protected)) rules.Add(rule.DeepClone());
        var direct = EnsureFreedom(root);
        var allowOnly = (processes.Length > 0 && appsThroughVpn) || (domains.Length > 0 && sitesThroughVpn);

        void AddSelection(string field, string[] matches, bool viaVpn)
        {
            if (matches.Length == 0) return;
            if (viaVpn)
            {
                foreach (var original in existing)
                {
                    if (Protected(original) || original["domain"] is null || !IsVpnRoute(root, original)) continue;
                    var scoped = (JsonObject)original.DeepClone();
                    // Never widen a special route to sites outside the user's selection.
                    if (field == "domain")
                    {
                        var intersection = Values(original["domain"]).SelectMany(pattern =>
                            matches.Select(site => IntersectDomain(pattern, site))).OfType<string>().Distinct().ToArray();
                        if (intersection.Length == 0) continue;
                        scoped["domain"] = Strings(intersection);
                    }
                    else
                    {
                        if (original["process"] is not null) continue;
                        scoped["process"] = Strings(matches);
                    }
                    rules.Add(scoped);
                }
            }
            var overlay = viaVpn ? VpnTarget(root) : new JsonObject { ["outboundTag"] = direct };
            overlay["type"] = "field";
            overlay[field] = Strings(matches);
            rules.Add(overlay);
        }

        AddSelection("domain", domains.Select(d => "domain:" + d).ToArray(), sitesThroughVpn);
        AddSelection("process", processes, appsThroughVpn);
        if (allowOnly)
            rules.Add(new JsonObject { ["type"] = "field", ["network"] = "tcp,udp", ["outboundTag"] = direct });
        else
            foreach (var rule in existing.Where(r => !Protected(r))) rules.Add(rule.DeepClone());
        return rules;
    }

    private static string? IntersectDomain(string pattern, string site)
    {
        static bool Within(string host, string parent) =>
            host.Equals(parent, StringComparison.OrdinalIgnoreCase) || host.EndsWith("." + parent, StringComparison.OrdinalIgnoreCase);
        var domain = site["domain:".Length..];
        if (pattern.StartsWith("full:", StringComparison.Ordinal))
            return Within(pattern[5..], domain) ? pattern : null;
        if (!pattern.StartsWith("domain:", StringComparison.Ordinal)) return null;
        var parent = pattern[7..];
        return Within(domain, parent) ? site : Within(parent, domain) ? pattern : null;
    }

    private static void AddProbeRoute(JsonObject root, JsonObject target, ConnectivityProbe probe)
    {
        root["inbounds"]!.AsArray().Add(probe.Inbound());
        var routing = Routing(root);
        routing["rules"] ??= new JsonArray();
        target["type"] = "field";
        target["inboundTag"] = new JsonArray(probe.Tag);
        target["network"] = "tcp";
        target["port"] = "443";
        routing["rules"]!.AsArray().Insert(0, target);
    }
}
