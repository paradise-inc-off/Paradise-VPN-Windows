using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ParadiseVPN.Core.Vpn;

public sealed record FragmentationOptions
{
    private static readonly Regex RangePattern = new(@"^([0-9]{1,4})(?:-([0-9]{1,4}))?$");
    public static FragmentationOptions Default { get; } = new(false, "tlshello", "100-200", "10-20");

    public bool Enabled { get; }
    public string Packets { get; }
    public string Length { get; }
    public string Interval { get; }

    private FragmentationOptions(bool enabled, string packets, string length, string interval)
    {
        Enabled = enabled;
        Packets = packets;
        Length = length;
        Interval = interval;
    }

    public static FragmentationOptions? Create(bool enabled, string packets, string length, string interval)
    {
        length = length.Trim();
        interval = interval.Trim();
        return packets is "tlshello" or "1-3" && IsRange(length, 1, 1500) && IsRange(interval, 0, 1000)
            ? new FragmentationOptions(enabled, packets, length, interval)
            : null;
    }

    public static FragmentationOptions Restore(string value)
    {
        var fields = value.Split(';');
        return fields.Length == 4 && fields[0] is "0" or "1"
            ? Create(fields[0] == "1", fields[1], fields[2], fields[3]) ?? Default
            : Default;
    }

    public string Store() => $"{(Enabled ? 1 : 0)};{Packets};{Length};{Interval}";

    private static bool IsRange(string value, int min, int max)
    {
        var match = RangePattern.Match(value);
        if (!match.Success) return false;
        var first = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var last = match.Groups[2].Success
            ? int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)
            : first;
        return first >= min && first <= last && last <= max;
    }

    internal void Apply(JsonObject profile)
    {
        if (!Enabled || profile["outbounds"] is not JsonArray outbounds) return;
        foreach (var outbound in outbounds.OfType<JsonObject>())
        {
            if (outbound["protocol"]?.ToString() is not ("vless" or "vmess" or "trojan" or "shadowsocks") ||
                outbound["streamSettings"] is not JsonObject stream ||
                stream["security"]?.ToString() is not ("tls" or "reality") ||
                stream["network"]?.ToString() is not (null or "" or "tcp" or "raw" or "ws" or "websocket" or "httpupgrade" or "xhttp" or "splithttp"))
                continue;

            if (stream["finalmask"] is not (null or JsonObject)) continue;
            var mask = stream["finalmask"] as JsonObject ?? new JsonObject();
            // The profile may depend on how its own TCP masks are ordered.
            if (mask["tcp"] is not (null or JsonArray { Count: 0 })) continue;
            mask["tcp"] = new JsonArray(new JsonObject
            {
                ["type"] = "fragment",
                ["settings"] = new JsonObject
                {
                    ["packets"] = Packets,
                    ["lengths"] = new JsonArray(Length),
                    ["delays"] = new JsonArray(Interval),
                },
            });
            if (mask.Parent is null) stream["finalmask"] = mask;
        }
    }
}
