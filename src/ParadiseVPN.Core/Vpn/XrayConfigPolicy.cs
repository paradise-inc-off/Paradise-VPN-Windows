using System.Text.Json.Nodes;

namespace ParadiseVPN.Core.Vpn;

public static class XrayConfigPolicy
{
    private static readonly HashSet<string> Sections = new(StringComparer.Ordinal)
    {
        "remarks", "remark", "name", "ps", "log", "dns", "fakedns", "routing",
        "inbounds", "outbounds", "policy", "stats", "observatory", "burstObservatory"
    };

    private static readonly HashSet<string> OutboundProtocols = new(StringComparer.OrdinalIgnoreCase)
    {
        "vless", "vmess", "trojan", "shadowsocks", "hysteria", "hysteria2", "wireguard",
        "socks", "http", "freedom", "blackhole", "dns", "loopback"
    };

    private static readonly HashSet<string> DeniedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "file", "scriptFile", "certificateFile", "keyFile", "masterKeyLog", "keyLog", "env"
    };

    public static void ValidateProfile(JsonObject config)
    {
        foreach (var field in config)
            if (!Sections.Contains(field.Key))
                throw new InvalidOperationException($"Unsupported Xray section: {field.Key}");

        if (config["log"] is JsonObject log)
            foreach (var field in log)
                if ((field.Key.Equals("access", StringComparison.OrdinalIgnoreCase) ||
                     field.Key.Equals("error", StringComparison.OrdinalIgnoreCase)) &&
                    field.Value is not null && ReadString(field.Value) is not ("" or "none"))
                    throw new InvalidOperationException("Xray profile cannot choose a log file.");

        if (config["outbounds"] is not JsonArray outbounds ||
            outbounds.Any(node => node is not JsonObject outbound ||
                ReadString(outbound["protocol"]) is not { } protocol || !OutboundProtocols.Contains(protocol)))
            throw new InvalidOperationException("Unsupported Xray outbound.");

        Visit(config, 0);
    }

    public static void ValidateTunnel(string json)
    {
        var config = JsonNode.Parse(json) as JsonObject ?? throw new InvalidOperationException("Invalid Xray configuration.");
        ValidateProfile(config);
        if (config["inbounds"] is not JsonArray { Count: 1 or 2 } inbounds ||
            inbounds[0] is not JsonObject inbound || ReadString(inbound["protocol"]) != "tun" ||
            inbound.Any(field => field.Key is not ("tag" or "port" or "protocol" or "settings" or "sniffing")) ||
            inbound["settings"] is not JsonObject settings ||
            settings.Any(field => field.Key is not ("name" or "desc" or "mtu" or "userLevel" or "gateway" or
                "dns" or "autoSystemRoutingTable" or "autoOutboundsInterface" or "autoSystemWfpBlockLeak")) ||
            ReadString(settings["name"]) != "ParadiseVPN" ||
            !JsonNode.DeepEquals(settings["autoSystemRoutingTable"], new JsonArray("0.0.0.0/0")) ||
            !JsonNode.DeepEquals(settings["autoSystemWfpBlockLeak"], new JsonArray("dns", "misconfigtun")))
            throw new InvalidOperationException("Invalid privileged TUN configuration.");

        if (inbounds.Count == 2 && !IsLoopbackProbe(inbounds[1], ReadString(inbound["tag"])))
            throw new InvalidOperationException("Invalid tunnel health check entry point.");
    }

    private static bool IsLoopbackProbe(JsonNode? node, string? tunTag)
    {
        if (node is not JsonObject probe ||
            probe.Any(field => field.Key is not ("tag" or "protocol" or "listen" or "port" or "settings")) ||
            ReadString(probe["protocol"]) != "http" || ReadString(probe["listen"]) != "127.0.0.1" ||
            probe["port"] is not JsonValue portValue || !portValue.TryGetValue<int>(out var port) || port is < 1024 or > 65535 ||
            ReadString(probe["tag"]) is not { } tag || tag == tunTag || !tag.StartsWith(ConnectivityProbe.TagPrefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(tag[ConnectivityProbe.TagPrefix.Length..], "N", out _) ||
            probe["settings"] is not JsonObject { Count: 2 } settings ||
            !JsonNode.DeepEquals(settings["allowTransparent"], JsonValue.Create(false)) ||
            settings["users"] is not JsonArray { Count: 1 } users || users[0] is not JsonObject { Count: 2 } account ||
            ReadString(account["user"]) != ConnectivityProbe.User ||
            ReadString(account["pass"]) is not { Length: 64 } password)
            return false;
        return password.All(Uri.IsHexDigit);
    }

    private static string? ReadString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static void Visit(JsonNode? node, int depth)
    {
        if (depth > 32) throw new InvalidOperationException("Xray profile is too deeply nested.");
        if (node is JsonObject obj)
        {
            foreach (var item in obj)
            {
                if (DeniedKeys.Contains(item.Key) ||
                    (item.Key.Equals("allowInsecure", StringComparison.OrdinalIgnoreCase) &&
                        !JsonNode.DeepEquals(item.Value, JsonValue.Create(false))))
                    throw new InvalidOperationException("Unsafe Xray profile option.");
                if ((item.Key.Equals("address", StringComparison.OrdinalIgnoreCase) ||
                     item.Key.Equals("listen", StringComparison.OrdinalIgnoreCase)) &&
                    ReadString(item.Value)?.TrimStart() is { } endpoint &&
                    (endpoint.StartsWith('/') || endpoint.StartsWith('@') || endpoint.StartsWith('\\')))
                    throw new InvalidOperationException("Local Xray socket paths are unsupported.");
                Visit(item.Value, depth + 1);
            }
        }
        else if (node is JsonArray list)
        {
            foreach (var item in list) Visit(item, depth + 1);
        }
        else if (ReadString(node)?.TrimStart() is { } text)
        {
            var scheme = text.Split(':', 2)[0];
            if (text.Contains(':') && (scheme.Equals("ext", StringComparison.OrdinalIgnoreCase) ||
                scheme.Equals("ext-domain", StringComparison.OrdinalIgnoreCase) ||
                scheme.Equals("ext-ip", StringComparison.OrdinalIgnoreCase) ||
                scheme.Equals("file", StringComparison.OrdinalIgnoreCase) ||
                scheme.Equals("unix", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("External Xray resources are unsupported.");
        }
    }
}
