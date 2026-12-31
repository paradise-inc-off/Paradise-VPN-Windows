using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.Core.Vpn;

public sealed partial class XrayConfigBuilder
{
    private static readonly HashSet<string> ProxyProtocols = new(StringComparer.OrdinalIgnoreCase)
    { "vless", "vmess", "trojan", "shadowsocks", "hysteria", "hysteria2", "wireguard", "socks", "http" };
    private static readonly string[] ProfileMetadata = ["configId", "id"];
    private static readonly Regex CountryPattern = new(@"(?:^|[\s_|-])(?<code>DE|NL|FI|SE|FR|GB|UK|US|PL|RU|CH|AT|CZ|BG|NO|EE|LV|LT)(?:$|[\s_|-])", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    private static string Digest(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    // Keep the old exact hash only for deduplication and migration of saved selections.
    private static string LegacyId(JsonObject profile) => "profile-" + Digest(profile.ToJsonString());
    private static string? Label(JsonObject profile) => new[] { "remarks", "remark", "name", "ps" }.Select(key => Text(profile[key])).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
    private static bool ContainsTemplate(JsonNode? node) => node switch
    {
        JsonObject obj => obj.Any(pair => pair.Key == "injectHosts" || ContainsTemplate(pair.Value)),
        JsonArray array => array.Any(ContainsTemplate), _ => false
    };
    private static IReadOnlyList<JsonObject> Profiles(string rawJson)
    {
        var node = JsonNode.Parse(rawJson) ?? throw new JsonException(L("Пустой каталог XRAY_JSON. Обновите подписку.", "Empty XRAY_JSON catalog."));
        if (node is JsonObject envelope && envelope["outbounds"] is null) node = envelope["configs"] ?? envelope["profiles"] ?? node;
        var profiles = node is JsonArray array ? array.Select(n => n as JsonObject ?? throw new JsonException(L("Каждый профиль должен быть объектом JSON. Запросите готовые профили у сервера.", "Each profile must be a JSON object."))).ToArray()
            : node is JsonObject item ? new[] { item } : throw new JsonException(L("Ожидается объект, массив или оболочка configs/profiles. Запросите подписку XRAY_JSON.", "Expected object, array, configs or profiles envelope."));
        if (profiles.Length == 0) throw new InvalidOperationException(L("В подписке нет полных профилей. Обновите подписку.", "No complete profiles in subscription."));
        foreach (var profile in profiles)
        {
            // Provider metadata does not configure Xray. Strip it at the subscription boundary.
            profile.Remove("meta");
            if (ContainsTemplate(profile)) throw new InvalidOperationException(L("Шаблон провайдера не раскрыт. Запросите полные готовые профили XRAY_JSON.", "Unexpanded provider template: request complete XRAY_JSON profiles."));
            if (profile["outbounds"] is not JsonArray outbounds || !outbounds.OfType<JsonObject>().Any(o => ProxyProtocols.Contains(Text(o["protocol"]) ?? "")))
                throw new InvalidOperationException(L("Нужен полный профиль с прокси-выходом. Подписки только с URI не поддерживаются.", "A complete profile with proxy outbounds is required; URI-only subscriptions are unsupported."));
            var validated = (JsonObject)profile.DeepClone();
            foreach (var key in ProfileMetadata) validated.Remove(key);
            XrayConfigPolicy.ValidateProfile(validated);
            var tags = outbounds.OfType<JsonObject>().Select(o => Text(o["tag"])).Where(t => !string.IsNullOrEmpty(t)).ToArray();
            if (tags.Distinct(StringComparer.Ordinal).Count() != tags.Length) throw new InvalidOperationException(L("Повторяющиеся outbounds[].tag. Запросите профиль с уникальными тегами выходов.", "Duplicate outbounds[].tag values."));
        }
        return profiles.GroupBy(LegacyId, StringComparer.Ordinal).Select(group => group.First()).ToArray();
    }
    public IReadOnlyList<VpnLocation> ParseLocations(string rawJson, IReadOnlyList<SubscriptionNode>? subscriptionNodes = null, IReadOnlyList<ServerInfo>? cabinetServers = null)
    {
        return DescribeProfiles(Profiles(rawJson));
    }

    private static string StableKey(JsonObject profile)
    {
        foreach (var key in new[] { "configId", "id" })
            if (profile[key] is JsonValue value && !string.IsNullOrWhiteSpace(value.ToString()))
                return "config-" + Digest(value.ToString());

        var endpoints = new List<string>();
        foreach (var outbound in profile["outbounds"]!.AsArray().OfType<JsonObject>())
        {
            var protocol = Text(outbound["protocol"]);
            if (!ProxyProtocols.Contains(protocol ?? "") || outbound["settings"] is not JsonObject settings) continue;
            var servers = settings["vnext"] as JsonArray ?? settings["servers"] as JsonArray;
            IEnumerable<JsonObject> entries = servers is null ? [settings] : servers.OfType<JsonObject>();
            foreach (var entry in entries)
                if (Text(entry["address"]) is string address)
                    endpoints.Add($"{protocol}|{address.Trim().ToLowerInvariant()}|{ReadPort(entry["port"])}");
        }
        if (endpoints.Count != 0) return "endpoint-" + Digest(JsonSerializer.Serialize(endpoints.Order(StringComparer.Ordinal)));
        return "outbounds-" + Digest(profile["outbounds"]!.ToJsonString());
    }

    private static VpnLocation[] DescribeProfiles(IReadOnlyList<JsonObject> profiles)
    {
        var names = profiles.Select(DisplayName).ToArray();
        var automatic = names.Select(IsAutoName).ToArray();
        var singleNamedAuto = automatic.Count(value => value) == 1;
        if (!automatic.Any(a => a))
        {
            var candidates = Enumerable.Range(0, profiles.Count).Where(i => ContainsBalancer(profiles[i])).ToArray();
            if (candidates.Length == 1) automatic[candidates[0]] = true;
        }
        var ids = profiles.Select((p, i) => singleNamedAuto && automatic[i] ? "auto" : StableKey(p)).ToArray();
        // Ambiguous endpoints must never silently resolve to the first matching name.
        var duplicates = ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return profiles.Select((profile, index) =>
        {
            var proxies = profile["outbounds"]!.AsArray().OfType<JsonObject>()
                .Where(o => ProxyProtocols.Contains(Text(o["protocol"]) ?? "")).ToArray();
            var endpoint = proxies.Length == 1 ? ReadEndpointInfo(proxies[0]) : (Address: (string?)null, Port: (int?)null);
            var name = names[index];
            var auto = automatic[index];
            var legacy = LegacyId(profile);
            return new VpnLocation(duplicates.Contains(ids[index]) ? legacy : ids[index], name,
                auto ? "AUTO" : InferCountryCode(name, endpoint.Address ?? ""),
                endpoint.Address ?? L("Полный профиль сервера", "Complete server profile"), auto,
                proxies.Length == 1 ? Text(proxies[0]["protocol"])!.ToUpperInvariant() : "XRAY", endpoint.Address, endpoint.Port)
            {
                LegacyId = legacy,
                ProbeEndpoints = auto ? [] : DescribeProbeEndpoints(profile, proxies)
            };
        }).ToArray();
    }

    public string Build(string rawJson, VpnLocation location, DnsProfile dnsProfile = DnsProfile.Automatic, IReadOnlyList<string>? directProcesses = null, IReadOnlyList<SubscriptionNode>? subscriptionNodes = null) =>
        Build(rawJson, location, dnsProfile, ApplicationRoutingMode.DirectBlockList, directProcesses, subscriptionNodes);
    public string Build(string rawJson, VpnLocation location, DnsProfile dnsProfile, ApplicationRoutingMode applicationRoutingMode, IReadOnlyList<string>? selectedProcesses,
        IReadOnlyList<SubscriptionNode>? subscriptionNodes = null, VpnConnectionMode connectionMode = VpnConnectionMode.Tun, bool domainRoutingEnabled = false,
        bool domainRoutingWhitelist = false, IReadOnlyList<string>? domainRules = null, bool blockAdsAndTrackers = false, FragmentationOptions? fragmentation = null, ConnectivityProbe? probe = null)
    {
        var original = ResolveProfile(Profiles(rawJson), location);
        if (dnsProfile != DnsProfile.Automatic) throw new InvalidOperationException(L("Для полных профилей выберите автоматический DNS. Замена серверного DNS не поддерживается.", "Complete profiles require automatic DNS; provider overrides are unsupported."));
        if (ContainsBalancer(original)) ValidateBalancers(original);
        if (!ContainsBalancer(original) && (probe is not null || selectedProcesses?.Count > 0 ||
            (domainRoutingEnabled && domainRules?.Count > 0)))
        {
            var exits = original["outbounds"]!.AsArray().OfType<JsonObject>().ToArray();
            var proxies = exits.Where(o => ProxyProtocols.Contains(Text(o["protocol"]) ?? "")).ToArray();
            if (proxies.Length == 1 && string.IsNullOrWhiteSpace(Text(proxies[0]["tag"])))
            {
                var tag = "paradise-proxy";
                while (exits.Any(o => Text(o["tag"]) == tag)) tag += "-1";
                proxies[0]["tag"] = tag;
            }
        }
        var root = (JsonObject)original.DeepClone();
        foreach (var key in ProfileMetadata) root.Remove(key);
        if (root["stats"] is null) root["stats"] = new JsonObject();
        AdaptInbounds(root, connectionMode, domainRoutingEnabled && domainRules is { Count: > 0 });
        ApplyOverlays(root, applicationRoutingMode, selectedProcesses, domainRoutingEnabled, domainRoutingWhitelist, domainRules);
        foreach (var property in original.Where(p => !ProfileMetadata.Contains(p.Key) && p.Key is not "inbounds" and not "routing" and not "outbounds"))
            if (!JsonNode.DeepEquals(property.Value, root[property.Key])) throw new InvalidOperationException(L($"Адаптация изменила защищённое поле {property.Key}. Подключение отменено.", $"Adaptation changed protected field: {property.Key}."));
        if (!JsonNode.DeepEquals(original["outbounds"], root["outbounds"]))
            EnsureOnlyAddedFreedom(original["outbounds"] as JsonArray, root["outbounds"] as JsonArray);
        if (blockAdsAndTrackers) ApplyAdBlocking(root);
        if (probe is not null) AddProbeRoute(root, VpnTarget(original), probe);
        fragmentation?.Apply(root);
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }
    private static void ApplyAdBlocking(JsonObject root)
    {
        if (root["outbounds"] is not JsonArray { Count: > 0 } outbounds ||
            root["inbounds"] is not JsonArray { Count: > 0 } inbounds)
            return;

        var routing = root["routing"] as JsonObject ?? new JsonObject();
        var rules = routing["rules"] as JsonArray ?? new JsonArray();
        var balancers = routing["balancers"] as JsonArray ?? new JsonArray();
        var selectors = balancers.OfType<JsonObject>()
            .SelectMany(balancer => balancer["selector"] as JsonArray ?? new JsonArray())
            .Select(Text).OfType<string>().ToArray();
        var usedTags = outbounds.OfType<JsonObject>().Select(outbound => Text(outbound["tag"]))
            .Concat(rules.OfType<JsonObject>().Select(rule => Text(rule["outboundTag"])))
            .Concat(balancers.OfType<JsonObject>().Select(balancer => Text(balancer["fallbackTag"])))
            .ToHashSet(StringComparer.Ordinal);

        // A new outbound must not match any of the provider's balancer prefixes.
        var tag = new[] { "paradise-ad-block", "local-ad-block", "_paradise-ad-block" }
            .FirstOrDefault(candidate => !usedTags.Contains(candidate) &&
                !selectors.Any(prefix => candidate.StartsWith(prefix, StringComparison.Ordinal)));
        if (tag is null)
        {
            tag = outbounds.OfType<JsonObject>()
                .Where(outbound => Text(outbound["protocol"]) == "blackhole")
                .Select(outbound => Text(outbound["tag"]))
                .FirstOrDefault(value => !string.IsNullOrEmpty(value));
            if (tag is null) return;
        }
        else
        {
            outbounds.Add(new JsonObject { ["tag"] = tag, ["protocol"] = "blackhole" });
        }

        var inboundTags = new JsonArray();
        foreach (var inbound in inbounds.OfType<JsonObject>())
        {
            inboundTags.Add(Text(inbound["tag"]));
            var sniffing = inbound["sniffing"] as JsonObject ?? new JsonObject();
            if (sniffing["enabled"] is JsonValue enabled && enabled.TryGetValue<bool>(out var active) && active)
                continue;
            sniffing["enabled"] = true;
            sniffing["metadataOnly"] = false;
            sniffing["routeOnly"] = true;
            sniffing["destOverride"] = new JsonArray("http", "tls", "quic");
            inbound["sniffing"] = sniffing;
        }

        rules.Insert(0, new JsonObject
        {
            ["type"] = "field", ["inboundTag"] = inboundTags,
            ["domain"] = new JsonArray("geosite:category-ads-all"), ["outboundTag"] = tag
        });
        routing["rules"] = rules;
        root["routing"] = routing;
    }

    private static void AdaptInbounds(JsonObject root, VpnConnectionMode mode, bool sniffDomains)
    {
        var inbounds = root["inbounds"] as JsonArray;
        var original = inbounds?.OfType<JsonObject>().FirstOrDefault(inbound => Text(inbound["protocol"]) is "socks" or "http" or "mixed" or "tun");
        var tag = Text(original?["tag"]) ?? "tun-in";
        if (mode == VpnConnectionMode.Proxy)
        {
            var socks = inbounds?.OfType<JsonObject>().FirstOrDefault(inbound => Text(inbound["protocol"]) is "socks" or "mixed");
            var http = inbounds?.OfType<JsonObject>().FirstOrDefault(inbound => Text(inbound["protocol"]) == "http");
            var socksTag = Text(socks?["tag"]) ?? "paradise-socks";
            var httpTag = Text(http?["tag"]) ?? "paradise-http";
            while (httpTag == socksTag) httpTag += "-http";
            var localSocks = ProxyInbound("socks", socksTag, 10808, socks ?? original);
            var localHttp = ProxyInbound("http", httpTag, 10809, http ?? original);
            if (sniffDomains)
            {
                EnableDomainSniffing(localSocks);
                EnableDomainSniffing(localHttp);
            }
            root["inbounds"] = new JsonArray(localSocks, localHttp);
            return;
        }
        var gateway = SelectGateway();
        var adapted = new JsonObject { ["tag"] = tag, ["port"] = 0, ["protocol"] = "tun" };
        if (original?["sniffing"] is JsonNode sniffing) adapted["sniffing"] = sniffing.DeepClone();
        if (sniffDomains) EnableDomainSniffing(adapted);
        var settings = new JsonObject();
        settings["name"] = "ParadiseVPN"; settings["desc"] = "Paradise VPN"; settings["mtu"] ??= 1500; settings["userLevel"] = 0;
        settings["gateway"] = new JsonArray(gateway + "/30");
        // Windows interface DNS is the IPv4 form of this profile's dns.servers. The dns object itself stays the resolver.
        settings["dns"] = InterfaceDns(root);
        settings["autoSystemRoutingTable"] = new JsonArray("0.0.0.0/0"); settings["autoOutboundsInterface"] = "auto";
        // misconfigtun blocks the IP family that has no route here. IPv6 has none, and Windows IPv6 stays enabled.
        settings["autoSystemWfpBlockLeak"] = new JsonArray("dns", "misconfigtun");
        if (ContainsColonText(settings))
            throw new InvalidOperationException(L("TUN-адаптер должен остаться IPv4. IPv6-шлюз и ::/0 не добавляются.", "The TUN adapter must stay IPv4. No IPv6 gateway or ::/0 is added."));
        adapted["settings"] = settings; root["inbounds"] = new JsonArray(adapted);
    }
    private static void EnableDomainSniffing(JsonObject inbound)
    {
        var settings = inbound["sniffing"] as JsonObject ?? new JsonObject();
        var overrides = settings["destOverride"] as JsonArray ?? new JsonArray();
        foreach (var protocol in new[] { "http", "tls", "quic" })
            if (!overrides.Any(value => Text(value) == protocol)) overrides.Add(protocol);
        settings["enabled"] = true;
        settings["metadataOnly"] = false;
        settings["routeOnly"] ??= true;
        settings["destOverride"] = overrides;
        inbound["sniffing"] = settings;
    }

    private static bool ContainsColonText(JsonNode? node) => node switch
    {
        JsonObject obj => obj.Any(pair => ContainsColonText(pair.Value)),
        JsonArray array => array.Any(ContainsColonText),
        JsonValue value when value.TryGetValue<string>(out var text) => text.Contains(':'),
        _ => false
    };
    private static JsonObject ProxyInbound(string protocol, string tag, int port, JsonObject? original)
    {
        var inbound = new JsonObject { ["protocol"] = protocol, ["tag"] = tag, ["listen"] = "127.0.0.1", ["port"] = port,
            ["settings"] = protocol == "socks" ? new JsonObject { ["auth"] = "noauth", ["udp"] = true } : new JsonObject() };
        if (original?["sniffing"] is JsonNode sniffing) inbound["sniffing"] = sniffing.DeepClone();
        return inbound;
    }
    private static string SelectGateway()
    {
        var addresses = NetworkInterface.GetAllNetworkInterfaces().SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Where(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).ToArray();
        for (var subnet = 89; subnet < 255; subnet++)
        {
            var candidate = IPAddress.Parse($"10.{subnet}.0.1").GetAddressBytes();
            if (addresses.Any(a => a.Address.GetAddressBytes().Zip(candidate, (x, y) => (byte)(x ^ y)).Zip(a.IPv4Mask.GetAddressBytes(), (d, m) => d & m).All(part => part == 0))) continue;
            return $"10.{subnet}.0.1";
        }
        throw new InvalidOperationException(L("Для TUN нет свободной частной подсети IPv4. Проверьте сетевые адаптеры.", "No unused private IPv4 subnet available for TUN."));
    }
    private static JsonArray InterfaceDns(JsonObject root)
    {
        var addresses = new List<string>();
        foreach (var host in DnsHosts(root))
        {
            if (IPAddress.TryParse(host, out var parsed))
            {
                if (parsed.AddressFamily == AddressFamily.InterNetwork) addresses.Add(parsed.ToString());
                continue;
            }
            try
            {
                foreach (var resolved in Dns.GetHostAddresses(host))
                    if (resolved.AddressFamily == AddressFamily.InterNetwork) addresses.Add(resolved.ToString());
            }
            catch (SocketException) { }
        }
        var distinct = addresses.Distinct(StringComparer.Ordinal).ToArray();
        if (distinct.Length == 0) throw new InvalidOperationException(L("В профиле нет доступного IPv4 DNS. Обновите подписку.", "No IPv4 DNS is available in this profile. Refresh your subscription."));
        return new JsonArray(distinct.Select(address => (JsonNode?)JsonValue.Create(address)).ToArray());
    }
    private static IReadOnlyList<string> DnsHosts(JsonObject root)
    {
        if (root["dns"]?["servers"] is not JsonArray servers) return [];
        var hosts = new List<string>();
        foreach (var entry in servers)
        {
            var address = (Text(entry) ?? (entry as JsonObject is { } obj ? Text(obj["address"]) : null))?.Trim();
            if (string.IsNullOrEmpty(address) || address is "localhost" or "fakedns" or "localhost+local") continue;
            if (address.Contains("://", StringComparison.Ordinal))
            {
                if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host)) hosts.Add(uri.Host);
                continue;
            }
            hosts.Add(address);
        }
        return hosts.Distinct(StringComparer.Ordinal).ToArray();
    }
    private static void ApplyOverlays(JsonObject root, ApplicationRoutingMode mode, IReadOnlyList<string>? selectedProcesses, bool domainsEnabled, bool whitelist, IReadOnlyList<string>? domainRules)
    {
        var processes = selectedProcesses?.Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.Ordinal).ToArray() ?? [];
        var domains = domainsEnabled ? domainRules?.Where(domain => !string.IsNullOrWhiteSpace(domain))
            .Select(domain => domain.Trim().TrimEnd('.').ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToArray() ?? [] : [];
        if (processes.Length == 0 && domains.Length == 0) return;
        if (processes.Any(path => !Path.IsPathFullyQualified(path))) throw new InvalidOperationException(L("Для маршрутизации приложений выберите полные пути к исполняемым файлам.", "Application routing requires absolute executable paths."));
        if (domains.Any(domain => Uri.CheckHostName(domain) != UriHostNameType.Dns)) throw new InvalidOperationException(L("Для маршрутизации сайтов укажите домены без схемы URL, путей и масок.", "Site routing requires domain names without URL schemes, paths or wildcards."));

        var routing = Routing(root);
        var existing = (routing["rules"] as JsonArray)?.OfType<JsonObject>().ToArray() ?? [];
        routing["rules"] = MergeRoutes(root, existing, processes, domains,
            mode == ApplicationRoutingMode.VpnAllowList, whitelist);
    }

    private static JsonObject Routing(JsonObject root)
    {
        if (root["routing"] is JsonObject routing) return routing;
        routing = new JsonObject();
        root["routing"] = routing;
        return routing;
    }
    private static string EnsureFreedom(JsonObject root)
    {
        var outbounds = root["outbounds"] as JsonArray ?? new JsonArray();
        root["outbounds"] = outbounds;
        var used = new HashSet<string>(StringComparer.Ordinal);
        string? direct = null;
        foreach (var outbound in outbounds.OfType<JsonObject>())
        {
            var tag = Text(outbound["tag"]) ?? "";
            if (tag.Length > 0) used.Add(tag);
            if (direct is null && string.Equals(Text(outbound["protocol"]), "freedom", StringComparison.OrdinalIgnoreCase) && tag.Length > 0) direct = tag;
        }
        if (direct is not null) return direct;
        var candidate = "direct";
        var suffix = 1;
        while (used.Contains(candidate)) candidate = "paradise-direct-" + suffix++;
        outbounds.Add(new JsonObject { ["protocol"] = "freedom", ["tag"] = candidate });
        return candidate;
    }
    private static void EnsureOnlyAddedFreedom(JsonArray? before, JsonArray? after)
    {
        if (before is null || after is null || after.Count <= before.Count) throw new InvalidOperationException(L("Адаптация изменила выходы профиля. Подключение отменено.", "Adaptation changed profile outbounds."));
        for (var index = 0; index < before.Count; index++)
            if (!JsonNode.DeepEquals(before[index], after[index])) throw new InvalidOperationException(L("Адаптация изменила выходы профиля. Подключение отменено.", "Adaptation changed profile outbounds."));
        for (var index = before.Count; index < after.Count; index++)
            if (!string.Equals(Text(after[index]?["protocol"]), "freedom", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(L("Адаптация изменила выходы профиля. Подключение отменено.", "Adaptation changed profile outbounds."));
    }
    private static JsonObject ResolveProfile(IReadOnlyList<JsonObject> profiles, VpnLocation location)
    {
        var locations = DescribeProfiles(profiles);
        var index = Array.FindIndex(locations, item => item.Id == location.Id || item.LegacyId == location.Id);
        if (index >= 0) return profiles[index];
        throw new InvalidOperationException(L("Локация изменилась. Выберите сервер заново.",
            "The location changed. Please select a server again."));
    }
    private static void ValidateBalancers(JsonObject root)
    {
        if (root["outbounds"] is not JsonArray outbounds) throw new InvalidOperationException(L("Auto-профиль не содержит outbound-серверов.", "The Auto profile has no outbounds."));
        var tags = outbounds.OfType<JsonObject>().Select(outbound => Text(outbound["tag"])).Where(tag => !string.IsNullOrWhiteSpace(tag)).Select(tag => tag!).ToHashSet(StringComparer.Ordinal);
        if (root["routing"]?["balancers"] is not JsonArray balancers) return;
        foreach (var balancer in balancers.OfType<JsonObject>())
        {
            var fallback = Text(balancer["fallbackTag"]);
            if (!string.IsNullOrEmpty(fallback) && !tags.Contains(fallback))
                throw new InvalidOperationException(L($"В профиле отсутствует резервный выход «{fallback}».", $"The profile is missing fallback outbound \"{fallback}\"."));
            if (!string.IsNullOrEmpty(fallback) || balancer["selector"] is not JsonArray selectors) continue;
            if (!selectors.Select(Text).OfType<string>().Any(prefix => tags.Any(tag => tag.StartsWith(prefix, StringComparison.Ordinal))))
                throw new InvalidOperationException(L("Ни один селектор балансировщика не совпадает с выходом профиля.", "No balancer selector matches a profile outbound."));
        }
    }
    private static string DisplayName(JsonObject profile, int index)
    {
        var proxies = (profile["outbounds"] as JsonArray)?.OfType<JsonObject>().Where(outbound => ProxyProtocols.Contains(Text(outbound["protocol"]) ?? "")).ToArray() ?? [];
        return Label(profile) ?? (proxies.Length == 1 ? Text(proxies[0]["tag"]) : null) ?? L($"Профиль {index + 1}", $"Profile {index + 1}");
    }
    private static bool IsAutoName(string? name) => Regex.IsMatch(
        Regex.Replace(name ?? "", @"\[[^]]*\]", ""), @"\bauto\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    public static bool UsesBalancer(string config) => JsonNode.Parse(config) is JsonObject profile && ContainsBalancer(profile);
    private static bool ContainsBalancer(JsonObject profile) => profile["routing"]?["balancers"] is JsonArray { Count: > 0 };
    private static (string? Address, int? Port) ReadEndpointInfo(JsonObject outbound)
    {
        if (outbound["settings"] is not JsonObject settings)
            return (null, null);
        if (settings["vnext"] is JsonArray vnext && vnext.FirstOrDefault() is JsonObject next)
            return (next["address"]?.GetValue<string>(), ReadPort(next["port"]));
        if (settings["servers"] is JsonArray servers && servers.FirstOrDefault() is JsonObject server)
            return (server["address"]?.GetValue<string>(), ReadPort(server["port"]));
        return (null, null);
    }

    private static VpnProbeEndpoint[] DescribeProbeEndpoints(JsonObject profile, JsonObject[] proxies)
    {
        var route = FindVpnTarget(profile);
        IEnumerable<(JsonObject Outbound, bool IsFallback)> candidates = proxies.Select(outbound => (outbound, false));
        if (Text(route?["outboundTag"]) is string outboundTag)
            candidates = candidates.Where(candidate => Text(candidate.Outbound["tag"]) == outboundTag);
        else if (profile["routing"]?["balancers"] is JsonArray { Count: > 0 } balancers)
        {
            var balancerTag = Text(route?["balancerTag"]);
            candidates = balancers.OfType<JsonObject>()
                .Where(balancer => balancerTag is null || Text(balancer["tag"]) == balancerTag)
                .SelectMany(balancer => BalancerOutbounds(profile, balancer))
                .Where(candidate => ProxyProtocols.Contains(Text(candidate.Outbound["protocol"]) ?? ""));
        }

        return candidates.SelectMany(candidate => ReadProbeEndpoints(candidate.Outbound, candidate.IsFallback))
            .OrderBy(endpoint => endpoint.IsFallback)
            .DistinctBy(endpoint => (endpoint.Address.ToUpperInvariant(), endpoint.Port))
            .ToArray();
    }

    private static IEnumerable<VpnProbeEndpoint> ReadProbeEndpoints(JsonObject outbound, bool isFallback)
    {
        if (outbound["settings"] is not JsonObject settings) yield break;
        var servers = settings["vnext"] as JsonArray ?? settings["servers"] as JsonArray;
        IEnumerable<JsonObject> entries = servers is null ? [settings] : servers.OfType<JsonObject>();
        foreach (var entry in entries)
        {
            if (Text(entry["address"])?.Trim() is { Length: > 0 } address &&
                ReadPort(entry["port"]) is > 0 and <= 65535 and int port)
                yield return new VpnProbeEndpoint(address, port, isFallback);
        }
    }

    private static int? ReadPort(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<int>(out var port) ? port :
        int.TryParse(node?.ToString(), out var parsed) ? parsed : null;

    private static string InferCountryCode(string tag, string endpoint)
    {
        if (tag.Contains("romania", StringComparison.OrdinalIgnoreCase) || tag.Contains("румыни", StringComparison.OrdinalIgnoreCase) || endpoint.StartsWith("ro.", StringComparison.OrdinalIgnoreCase))
            return "RO";
        var match = CountryPattern.Match($" {tag} ");
        if (match.Success)
        {
            var code = match.Groups["code"].Value.ToUpperInvariant();
            return code == "UK" ? "GB" : code;
        }

        var named = MatchCountryName(tag);
        if (named is not null)
            return named;

        var host = endpoint.ToLowerInvariant();
        var prefix = host.Split('.').FirstOrDefault();
        if (prefix is "fl" or "fi") return "FI";
        if (prefix is "nl" or "nlo") return "NL";
        if (prefix is "de") return "DE";
        if (prefix is "pl") return "PL";
        if (prefix is "se") return "SE";
        if (prefix is "no") return "NO";
        if (prefix is "bg") return "BG";
        if (prefix is "ee") return "EE";
        if (prefix is "lv") return "LV";
        if (prefix is "lt") return "LT";

        var suffix = endpoint.Split('.').LastOrDefault()?.ToUpperInvariant();
        return suffix is "DE" or "NL" or "FI" or "SE" or "FR" or "UK" or "US" or "PL" or "RU" or "CH" or "AT" or "CZ" or "BG" or "NO" or "EE" or "LV" or "LT"
            ? suffix == "UK" ? "GB" : suffix
            : "WORLD";
    }

    private static string? MatchCountryName(string tag)
    {
        (string Code, string Word)[] names =
        [
            ("CZ", "czech"), ("CZ", "чех"),
            ("DE", "german"), ("DE", "герман"),
            ("EE", "eston"), ("EE", "эстон"),
            ("FI", "finland"), ("FI", "финлянд"),
            ("NL", "netherland"), ("NL", "holland"), ("NL", "нидерланд"), ("NL", "голлан"),
            ("PL", "poland"), ("PL", "польш"),
            ("SE", "sweden"), ("SE", "швед"),
            ("FR", "france"), ("FR", "french"), ("FR", "франц"),
            ("GB", "britain"), ("GB", "united kingdom"), ("GB", "великобрит"),
            ("US", "america"), ("US", "сша"),
            ("AT", "austria"), ("AT", "австри"),
            ("BG", "bulgaria"), ("BG", "болгар"),
            ("NO", "norway"), ("NO", "норве"),
            ("LV", "latvia"), ("LV", "латв"),
            ("LT", "lithuania"), ("LT", "литв"),
            ("RO", "romania"), ("RO", "румын"),
            ("CH", "switzerland"), ("CH", "швейцар"),
            ("RU", "russia"), ("RU", "росси")
        ];
        foreach (var (code, word) in names)
        {
            if (word == "austria" && tag.Contains("australia", StringComparison.OrdinalIgnoreCase))
                continue;
            if (tag.Contains(word, StringComparison.OrdinalIgnoreCase))
                return code;
        }
        return null;
    }

    private static bool IsInternalTag(string tag)
    {
        var normalized = tag.ToLowerInvariant().Trim();
        return normalized.Contains("default-squad") ||
               normalized.Contains("emergency-out") ||
               normalized.Contains("обход белых списков") ||
               normalized.Contains("whitelist") ||
               normalized.Contains("auto") ||
               normalized.Contains("авто") ||
               normalized.Contains("balancer") ||
               normalized is "direct" or "block" or "dns-out";
    }

    private static string FriendlyName(string tag, string countryCode, int ordinal)
    {
        var byCountry = countryCode.ToUpperInvariant() switch
        {
            "DE" => L("Германия", "Germany"),
            "FI" => L("Финляндия", "Finland"),
            "NL" => L("Нидерланды", "Netherlands"),
            "PL" => L("Польша", "Poland"),
            "SE" => L("Швеция", "Sweden"),
            "NO" => L("Норвегия", "Norway"),
            "EE" => L("Эстония", "Estonia"),
            "LV" => L("Латвия", "Latvia"),
            "LT" => L("Литва", "Lithuania"),
            "FR" => L("Франция", "France"),
            "GB" => L("Великобритания", "United Kingdom"),
            "US" => L("США", "United States"),
            "RU" => L("Россия", "Russia"),
            "BG" => L("Болгария", "Bulgaria"),
            "CH" => L("Швейцария", "Switzerland"),
            "AT" => L("Австрия", "Austria"),
            "CZ" => L("Чехия", "Czechia"),
            _ => null
        };
        if (byCountry is not null)
            return byCountry;

        var clean = tag.Replace("_", " ").Replace("|", " · ").Trim();
        if (clean.StartsWith("proxy", StringComparison.OrdinalIgnoreCase))
            return L($"Сервер {ordinal}", $"Server {ordinal}");
        return clean.Length > 42 ? clean[..39] + "…" : clean;
    }

    public static JsonObject? OutboundFromProxyUri(string rawUri, string tag)
    {
        try
        {
            var scheme = rawUri.Split("://", 2, StringSplitOptions.None)[0].ToLowerInvariant();
            if (scheme == "vless")
            {
                var afterScheme = rawUri.Split("://", 2, StringSplitOptions.None)[1];
                var parts = afterScheme.Split(new[] { '?', '#' });
                var main = parts[0];
                var userHost = main.Split('@');
                var uuid = userHost[0];
                var hostPort = userHost[1].Split(':');
                var host = hostPort[0].Trim('[', ']');
                var port = int.Parse(hostPort[1]);

                var queryText = parts.Length > 1 && rawUri.Contains('?') ? rawUri[(rawUri.IndexOf('?') + 1)..].Split('#')[0] : "";
                var query = ParseQuery(queryText);

                var network = query.GetValueOrDefault("type") ?? query.GetValueOrDefault("network") ?? "tcp";
                var security = query.GetValueOrDefault("security") ?? "none";
                var flow = query.GetValueOrDefault("flow");
                var sni = query.GetValueOrDefault("sni") ?? query.GetValueOrDefault("peer") ?? host;
                var pbk = query.GetValueOrDefault("pbk");
                var sid = query.GetValueOrDefault("sid");
                var fp = query.GetValueOrDefault("fp") ?? "chrome";
                var path = query.GetValueOrDefault("path") ?? "/";
                var hostHeader = query.GetValueOrDefault("host") ?? sni;

                var userObj = new JsonObject
                {
                    ["id"] = uuid,
                    ["encryption"] = "none"
                };
                if (!string.IsNullOrWhiteSpace(flow))
                    userObj["flow"] = flow;

                var outbound = new JsonObject
                {
                    ["tag"] = tag,
                    ["protocol"] = "vless",
                    ["settings"] = new JsonObject
                    {
                        ["vnext"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["address"] = host,
                                ["port"] = port,
                                ["users"] = new JsonArray { userObj }
                            }
                        }
                    }
                };

                var streamSettings = new JsonObject
                {
                    ["network"] = network,
                    ["security"] = security
                };

                if (string.Equals(security, "reality", StringComparison.OrdinalIgnoreCase))
                {
                    streamSettings["realitySettings"] = new JsonObject
                    {
                        ["serverName"] = sni,
                        ["fingerprint"] = fp,
                        ["publicKey"] = pbk ?? "",
                        ["shortId"] = sid ?? "",
                        ["spiderX"] = query.GetValueOrDefault("spx") ?? ""
                    };
                }
                else if (string.Equals(security, "tls", StringComparison.OrdinalIgnoreCase))
                {
                    streamSettings["tlsSettings"] = new JsonObject
                    {
                        ["serverName"] = sni,
                        ["fingerprint"] = fp
                    };
                }

                if (string.Equals(network, "xhttp", StringComparison.OrdinalIgnoreCase) || string.Equals(network, "splithttp", StringComparison.OrdinalIgnoreCase))
                {
                    streamSettings["xhttpSettings"] = new JsonObject
                    {
                        ["path"] = path,
                        ["host"] = hostHeader,
                        ["mode"] = query.GetValueOrDefault("mode") ?? "auto"
                    };
                }
                else if (string.Equals(network, "ws", StringComparison.OrdinalIgnoreCase))
                {
                    streamSettings["wsSettings"] = new JsonObject
                    {
                        ["path"] = path,
                        ["headers"] = new JsonObject { ["Host"] = hostHeader }
                    };
                }
                else if (string.Equals(network, "grpc", StringComparison.OrdinalIgnoreCase))
                {
                    streamSettings["grpcSettings"] = new JsonObject
                    {
                        ["serviceName"] = query.GetValueOrDefault("serviceName") ?? ""
                    };
                }

                outbound["streamSettings"] = streamSettings;
                return outbound;
            }
            else if (scheme == "trojan")
            {
                var afterScheme = rawUri.Split("://", 2, StringSplitOptions.None)[1];
                var parts = afterScheme.Split(new[] { '?', '#' });
                var main = parts[0];
                var userHost = main.Split('@');
                var password = userHost[0];
                var hostPort = userHost[1].Split(':');
                var host = hostPort[0].Trim('[', ']');
                var port = int.Parse(hostPort[1]);

                var queryText = parts.Length > 1 && rawUri.Contains('?') ? rawUri[(rawUri.IndexOf('?') + 1)..].Split('#')[0] : "";
                var query = ParseQuery(queryText);
                var sni = query.GetValueOrDefault("sni") ?? query.GetValueOrDefault("peer") ?? host;

                return new JsonObject
                {
                    ["tag"] = tag,
                    ["protocol"] = "trojan",
                    ["settings"] = new JsonObject
                    {
                        ["servers"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["address"] = host,
                                ["port"] = port,
                                ["password"] = password
                            }
                        }
                    },
                    ["streamSettings"] = new JsonObject
                    {
                        ["network"] = query.GetValueOrDefault("type") ?? "tcp",
                        ["security"] = query.GetValueOrDefault("security") ?? "tls",
                        ["tlsSettings"] = new JsonObject { ["serverName"] = sni }
                    }
                };
            }
            else if (scheme == "ss" || scheme == "shadowsocks")
            {
                var afterScheme = rawUri.Split("://", 2, StringSplitOptions.None)[1].Split('#')[0];
                if (afterScheme.Contains('@'))
                {
                    var userHost = afterScheme.Split('@');
                    var credsDecoded = DecodeBase64(userHost[0]) ?? userHost[0];
                    var credParts = credsDecoded.Split(':');
                    var method = credParts[0];
                    var password = credParts.Length > 1 ? credParts[1] : "";
                    var hostPort = userHost[1].Split(':');
                    return new JsonObject
                    {
                        ["tag"] = tag,
                        ["protocol"] = "shadowsocks",
                        ["settings"] = new JsonObject
                        {
                            ["servers"] = new JsonArray
                            {
                                new JsonObject
                                {
                                    ["address"] = hostPort[0].Trim('[', ']'),
                                    ["port"] = int.Parse(hostPort[1]),
                                    ["method"] = method,
                                    ["password"] = password
                                }
                            }
                        }
                    };
                }
            }
        }
        catch
        {
        }
        return null;
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
                result[Uri.UnescapeDataString(parts[0].Replace('+', ' '))] = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "";
        }
        return result;
    }

    private static string? DecodeBase64(string value)
    {
        var compact = new string(value.Where(character => !char.IsWhiteSpace(character)).ToArray())
            .Replace('-', '+')
            .Replace('_', '/');
        if (compact.Length < 4)
            return null;
        compact += new string('=', (4 - compact.Length % 4) % 4);
        try { return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(compact)); }
        catch { return null; }
    }

    private static string L(string russian, string english) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? english : russian;
}
