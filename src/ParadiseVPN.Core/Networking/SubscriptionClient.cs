using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ParadiseVPN.Core.Configuration;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Security;

namespace ParadiseVPN.Core.Networking;

public sealed class SubscriptionClient
{
    // A plain identity, like the Android locations request. A user agent that
    // contains "Xray" or "Happ" makes Remnawave return only the Auto profile,
    // which does not list every configured host.
    private static readonly SubscriptionIdentity Base64Identity =
        new($"ParadiseVPN-Windows/{AppOptions.Version}", "Windows");

    private static readonly HashSet<string> SupportedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "vless", "vmess", "trojan", "ss", "shadowsocks", "hysteria2", "tuic"
    };

    private static readonly SubscriptionIdentity[] XrayIdentities =
    [
        // Prefer the real client identity. The remaining identities mirror the
        // working Android client and reuse an existing Happ + Android XRAY_JSON
        // Response Rule without creating another Remnawave device: x-hwid stays
        // identical for every attempt.
        new(AppOptions.UserAgent, "Windows"),
        new("ParadiseVPN/0.8.6 (Android; Xray)", "Android"),
        new("Happ/3.3.6 ParadiseVPN/0.8.6 Android", "Android"),
        new("Happ/3.3.6 (Android)", "Android"),
        new("V2RayTUN ParadiseVPN/0.8.6 Android", "Android")
    ];

    private readonly HttpClient _http;
    private readonly HwidProvider _hwidProvider;

    public SubscriptionClient(HwidProvider hwidProvider, HttpClient? httpClient = null)
    {
        _hwidProvider = hwidProvider;
        _http = httpClient ?? BoundedHttp.Create(TimeSpan.FromSeconds(30));
    }

    public async Task<string> GetXrayJsonAsync(Uri subscriptionUri, CancellationToken cancellationToken = default)
    {
        if (!subscriptionUri.IsAbsoluteUri || subscriptionUri.Scheme != Uri.UriSchemeHttps || !subscriptionUri.IsDefaultPort || !string.IsNullOrEmpty(subscriptionUri.UserInfo) || !string.IsNullOrEmpty(subscriptionUri.Fragment))
            throw new CabinetApiException("Некорректная ссылка подписки.");

        CabinetApiException? lastError = null;
        foreach (var identity in XrayIdentities)
        {
            try
            {
                var payload = await RequestAsync(subscriptionUri, identity, cancellationToken);
                if (TryExtractXrayJson(payload, out var xrayJson))
                    return xrayJson;

                lastError = new CabinetApiException(
                    "Remnawave вернул другой формат подписки вместо XRAY_JSON.");
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (DeviceLimitException)
            {
                throw;
            }
            catch (CabinetApiException exception)
            {
                // The Android app intentionally retries different identities:
                // Remnawave Response Rules may return a different status/format
                // depending on User-Agent and x-device-os.
                lastError = exception;
            }
        }

        throw new CabinetApiException(
            "Remnawave не вернул XRAY_JSON даже в режиме совместимости Android/Happ. " +
            "Проверьте, что рабочее правило Happ + Android выдаёт XRAY_JSON.",
            lastError?.StatusCode ?? 0);
    }

    public async Task<IReadOnlyList<SubscriptionNode>> GetNodesAsync(
        Uri subscriptionUri,
        CancellationToken cancellationToken = default)
    {
        if (!subscriptionUri.IsAbsoluteUri || subscriptionUri.Scheme != Uri.UriSchemeHttps || !subscriptionUri.IsDefaultPort || !string.IsNullOrEmpty(subscriptionUri.UserInfo) || !string.IsNullOrEmpty(subscriptionUri.Fragment))
            throw new CabinetApiException("Некорректная ссылка подписки.");

        var payload = await RequestAsync(subscriptionUri, Base64Identity, cancellationToken, preferJson: false);
        var nodes = ParseNodes(payload)
            .Where(node => !IsInternalNode(node.Name))
            .GroupBy(node => node.Id, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToArray();
        if (nodes.Length == 0)
            throw new CabinetApiException("В подписке не найдено совместимых серверов.");
        return nodes;
    }

    private async Task<string> RequestAsync(
        Uri subscriptionUri,
        SubscriptionIdentity identity,
        CancellationToken cancellationToken,
        bool preferJson = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, subscriptionUri);
        request.Headers.UserAgent.ParseAdd(identity.UserAgent);
        if (preferJson)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain", 0.9));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*", 0.8));
        }
        else
        {
            // This is the exact Android fallback request used for readable
            // location names. Remnawave can choose its response by Accept too.
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));
        }
        request.Headers.TryAddWithoutValidation("x-hwid", _hwidProvider.GetOrCreate());
        request.Headers.TryAddWithoutValidation("x-device-os", identity.DeviceOs);
        request.Headers.TryAddWithoutValidation("x-ver-os", Environment.OSVersion.Version.ToString());
        request.Headers.TryAddWithoutValidation("x-device-model", "Paradise VPN for Windows");

        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        ThrowIfDeviceRejected(response);

        var payload = await BoundedHttp.ReadAsync(response.Content, 8 * 1024 * 1024, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    "Ссылка подписки недоступна для этого аккаунта.",
                HttpStatusCode.NotFound => "Не удалось получить конфигурацию подписки.",
                _ => $"Не удалось загрузить подписку (HTTP {(int)response.StatusCode})."
            };
            throw new CabinetApiException(message, response.StatusCode);
        }

        if (string.IsNullOrWhiteSpace(payload))
            throw new CabinetApiException("Подписка вернула пустой ответ.", response.StatusCode);
        if (LooksLikeHtml(payload))
            throw new CabinetApiException("Remnawave вернул HTML вместо конфигурации.", response.StatusCode);

        return payload;
    }

    private static void ThrowIfDeviceRejected(HttpResponseMessage response)
    {
        if (HeaderIsTrue(response, "x-hwid-max-devices-reached") ||
            HeaderIsTrue(response, "x-hwid-limit"))
        {
            throw new DeviceLimitException(
                ReadDeviceError(response) ??
                "Достигнут лимит устройств. Отключите старое устройство в разделе «Подписка».",
                response.StatusCode);
        }

        if (HeaderIsTrue(response, "x-hwid-not-supported"))
        {
            throw new DeviceLimitException(
                ReadDeviceError(response) ??
                "Сервер не принял идентификатор устройства. Обновите подписку ещё раз.",
                response.StatusCode);
        }
    }

    private static bool HeaderIsTrue(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) &&
        values.Any(value => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase));

    private static string? ReadDeviceError(HttpResponseMessage response)
    {
        foreach (var name in new[]
                 {
                     "x-hwid-error", "x-device-limit-message", "x-remnawave-error"
                 })
        {
            if (response.Headers.TryGetValues(name, out var values))
                return values.FirstOrDefault();
        }
        return null;
    }

    private static bool TryExtractXrayJson(string payload, out string xrayJson)
    {
        xrayJson = "";
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(payload.TrimStart('\uFEFF'));
        }
        catch (JsonException)
        {
            return false;
        }

        IEnumerable<JsonObject> candidates = root switch
        {
            JsonArray array => array.OfType<JsonObject>(),
            JsonObject obj when obj["configs"] is JsonArray configs => configs.OfType<JsonObject>(),
            JsonObject obj when obj["profiles"] is JsonArray profileItems => profileItems.OfType<JsonObject>(),
            JsonObject obj => [obj],
            _ => []
        };

        // Keep each complete profile independent. Outbounds with identical tags
        // in different profiles are not interchangeable.
        var profiles = candidates.ToArray();
        if (profiles.Length == 0 ||
            profiles.Any(profile => profile["outbounds"] is not JsonArray))
            return false;
        if (profiles.Any(profile => profile["remnawave"] is not null))
            throw new CabinetApiException(
                "Подписка содержит неразвёрнутый шаблон Remnawave. Требуется готовый XRAY_JSON. / " +
                "Subscription contains an unexpanded Remnawave template; ready XRAY_JSON is required.");

        xrayJson = new JsonArray(profiles.Select(profile => profile.DeepClone()).ToArray())
            .ToJsonString();
        return true;
    }

    private static IReadOnlyList<SubscriptionNode> ParseNodes(string payload)
    {
        var trimmed = payload.Trim();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            var jsonNodes = NodesFromXrayJson(trimmed);
            if (jsonNodes.Count > 0)
                return jsonNodes;
        }

        var direct = ParseProxyLines(trimmed);
        if (direct.Count > 0)
            return direct;

        var decoded = DecodeBase64(trimmed);
        if (string.IsNullOrWhiteSpace(decoded))
            return [];

        var decodedLines = ParseProxyLines(decoded);
        if (decodedLines.Count > 0)
            return decodedLines;

        return decoded.TrimStart().StartsWith('{') || decoded.TrimStart().StartsWith('[')
            ? NodesFromXrayJson(decoded)
            : [];
    }

    private static IReadOnlyList<SubscriptionNode> ParseProxyLines(string value) => value
        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(line => SupportedSchemes.Any(scheme => line.StartsWith($"{scheme}://", StringComparison.OrdinalIgnoreCase)))
        .Select(ParseProxyUri)
        .Where(node => node is not null)
        .Cast<SubscriptionNode>()
        .ToArray();

    private static SubscriptionNode? ParseProxyUri(string raw)
    {
        var scheme = raw.Split("://", 2, StringSplitOptions.None)[0].ToLowerInvariant();
        if (!SupportedSchemes.Contains(scheme))
            return null;

        if (scheme == "vmess")
        {
            var vmess = ParseVmess(raw);
            if (vmess is not null)
                return vmess;
        }

        Uri.TryCreate(raw, UriKind.Absolute, out var uri);
        var fragment = raw.Contains('#') ? raw[(raw.LastIndexOf('#') + 1)..] : "";
        var name = DecodeUriComponent(fragment);
        var queryText = uri?.Query.TrimStart('?') ??
                        (raw.Contains('?') ? raw[(raw.IndexOf('?') + 1)..].Split('#')[0] : "");
        var query = ParseQuery(queryText);
        var address = uri?.Host;
        int? port = uri is { IsDefaultPort: false } ? uri.Port : null;

        if (string.IsNullOrWhiteSpace(address))
        {
            var authority = raw.Split("://", 2, StringSplitOptions.None).Last()
                .Split(new[] { '?', '#' })[0];
            var hostPort = authority.Contains('@') ? authority[(authority.LastIndexOf('@') + 1)..] : authority;
            if (hostPort.StartsWith('[') && hostPort.Contains(']'))
            {
                address = hostPort[1..hostPort.IndexOf(']')];
                if (hostPort.Contains("]:"))
                    port = int.TryParse(hostPort[(hostPort.IndexOf("]:", StringComparison.Ordinal) + 2)..], out var parsedPort) ? parsedPort : null;
            }
            else
            {
                var separator = hostPort.LastIndexOf(':');
                if (separator > 0)
                {
                    address = hostPort[..separator];
                    port = int.TryParse(hostPort[(separator + 1)..], out var parsedPort) ? parsedPort : null;
                }
            }
        }

        name = string.IsNullOrWhiteSpace(name) ? address ?? "Paradise" : name;
        return new SubscriptionNode(
            ShortHash(raw),
            name,
            scheme.ToUpperInvariant(),
            address,
            port,
            ReadFirst(query, "type", "network", "transport"),
            ReadFirst(query, "security", "tls"),
            DetectCountryCode(name),
            raw);
    }

    private static SubscriptionNode? ParseVmess(string raw)
    {
        try
        {
            var encoded = raw.Split("://", 2, StringSplitOptions.None)[1].Split('#')[0];
            var decoded = DecodeBase64(encoded);
            if (string.IsNullOrWhiteSpace(decoded))
                return null;
            var json = JsonNode.Parse(decoded) as JsonObject;
            if (json is null)
                return null;
            var name = json["ps"]?.GetValue<string>() ?? "VMess";
            var address = json["add"]?.GetValue<string>();
            var portText = json["port"]?.ToString();
            return new SubscriptionNode(
                ShortHash(raw),
                name,
                "VMESS",
                address,
                int.TryParse(portText, out var port) ? port : null,
                json["net"]?.GetValue<string>(),
                json["tls"]?.GetValue<string>(),
                DetectCountryCode(name),
                raw);
        }
        catch
        {
            return null;
        }
    }

    private static IReadOnlyList<SubscriptionNode> NodesFromXrayJson(string raw)
    {
        if (!TryExtractXrayJson(raw, out var normalized) || JsonNode.Parse(normalized) is not JsonArray profiles)
            return [];

        var nodes = new List<SubscriptionNode>();
        foreach (var outbound in profiles.OfType<JsonObject>()
                     .SelectMany(profile => (profile["outbounds"] as JsonArray)?.OfType<JsonObject>() ?? []))
        {
            var protocol = outbound["protocol"]?.GetValue<string>();
            var tag = outbound["tag"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(protocol) || string.IsNullOrWhiteSpace(tag) || !SupportedSchemes.Contains(protocol))
                continue;
            var endpoint = ReadEndpoint(outbound);
            nodes.Add(new SubscriptionNode(
                ShortHash(outbound.ToJsonString()),
                tag,
                protocol.ToUpperInvariant(),
                endpoint.Address,
                endpoint.Port,
                outbound["streamSettings"]?["network"]?.GetValue<string>(),
                outbound["streamSettings"]?["security"]?.GetValue<string>(),
                DetectCountryCode(tag),
                null,
                outbound.ToJsonString()));
        }
        return nodes;
    }

    private static (string? Address, int? Port) ReadEndpoint(JsonObject outbound)
    {
        var settings = outbound["settings"] as JsonObject;
        var endpoint = (settings?["vnext"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault() ??
                       (settings?["servers"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault();
        return (endpoint?["address"]?.GetValue<string>(), ReadInt(endpoint?["port"]));
    }

    private static int? ReadInt(JsonNode? value) =>
        value is JsonValue jsonValue && jsonValue.TryGetValue<int>(out var number) ? number :
        int.TryParse(value?.ToString(), out var parsed) ? parsed : null;

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length > 0 && !string.IsNullOrWhiteSpace(parts[0]))
                result[DecodeUriComponent(parts[0])] = parts.Length > 1 ? DecodeUriComponent(parts[1]) : "";
        }
        return result;
    }

    private static string? ReadFirst(IReadOnlyDictionary<string, string> values, params string[] names) =>
        names.Select(name => values.TryGetValue(name, out var value) ? value : null)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string DecodeUriComponent(string value)
    {
        try { return Uri.UnescapeDataString(value.Replace('+', ' ')); }
        catch { return value; }
    }

    private static string? DecodeBase64(string value)
    {
        var compact = new string(value.Where(character => !char.IsWhiteSpace(character)).ToArray())
            .Replace('-', '+')
            .Replace('_', '/');
        if (compact.Length < 8)
            return null;
        compact += new string('=', (4 - compact.Length % 4) % 4);
        try { return Encoding.UTF8.GetString(Convert.FromBase64String(compact)); }
        catch (FormatException) { return null; }
    }

    private static string ShortHash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0, 8)).ToLowerInvariant();

    private static bool IsInternalNode(string name)
    {
        var normalized = name.ToLowerInvariant().Trim();
        return normalized.Contains("emergency-out") ||
               normalized.Contains("default-squad") ||
               normalized.Contains("обход белых списков") ||
               normalized.Contains("whitelist") ||
               normalized.Contains("auto") ||
               normalized.Contains("авто") ||
               normalized.Contains("balancer") ||
               normalized is "direct" or "block" or "dns-out";
    }

    private static string DetectCountryCode(string name)
    {
        var runes = name.EnumerateRunes().ToArray();
        for (var index = 0; index + 1 < runes.Length; index++)
        {
            if (runes[index].Value is >= 0x1F1E6 and <= 0x1F1FF &&
                runes[index + 1].Value is >= 0x1F1E6 and <= 0x1F1FF)
            {
                return string.Concat(
                    (char)('A' + runes[index].Value - 0x1F1E6),
                    (char)('A' + runes[index + 1].Value - 0x1F1E6));
            }
        }

        var normalized = name.ToLowerInvariant();
        foreach (var entry in CountryNames)
        {
            if (entry.Value.Any(normalized.Contains))
                return entry.Key;
        }
        return "WORLD";
    }

    private static readonly IReadOnlyDictionary<string, string[]> CountryNames =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["RO"] = ["romania", "румыни"],
            ["DE"] = ["germany", "deutschland", "германия"],
            ["FI"] = ["finland", "suomi", "финлянд"],
            ["BG"] = ["bulgaria", "болгар"],
            ["NL"] = ["netherlands", "holland", "нидерланд", "голланд"],
            ["PL"] = ["poland", "польш"],
            ["SE"] = ["sweden", "швец"],
            ["NO"] = ["norway", "норвег"],
            ["EE"] = ["estonia", "эстон"],
            ["LV"] = ["latvia", "латви"],
            ["LT"] = ["lithuania", "литв"],
            ["FR"] = ["france", "франц"],
            ["GB"] = ["united kingdom", "great britain", "britain", "англи", "британи"],
            ["US"] = ["united states", "usa", "сша", "america"],
            ["RU"] = ["russia", "росси"]
        };

    private static bool LooksLikeHtml(string payload)
    {
        var prefix = payload.TrimStart().Length > 512
            ? payload.TrimStart()[..512]
            : payload.TrimStart();
        return prefix.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase) ||
               prefix.StartsWith("<html", StringComparison.OrdinalIgnoreCase) ||
               prefix.Contains("<head", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record SubscriptionIdentity(string UserAgent, string DeviceOs);

    public sealed class DeviceLimitException(string message, HttpStatusCode statusCode)
        : CabinetApiException(message, statusCode)
    {
    }
}
