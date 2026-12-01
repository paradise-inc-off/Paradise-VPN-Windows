using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ParadiseVPN.Core.Models;

public sealed record VpnLocation(
    string Id,
    string Name,
    string CountryCode,
    string Endpoint,
    bool IsAutomatic = false,
    string Protocol = "VLESS",
    string? Address = null,
    int? Port = null,
    int? LatencyMs = null,
    bool IsReachable = false,
    DateTimeOffset? QualityCheckedAt = null,
    bool IsPinned = false)
{
    public string Flag => ResolvedCountryCode is { } code ? FlagEmoji(code) : IsAutomatic ? "" : "🌐";

    public string DisplayTitle
    {
        get
        {
            if (IsAutomatic)
                return "Auto";
            var title = SpaceRun.Replace(BracketNote.Replace(Name, " "), " ").Trim();
            title = StripRegionalIndicator(title);
            if (ResolvedCountryCode is { } code)
            {
                var prefixed = Regex.Match(title, @"^(?<code>[A-Za-z]{2})(?:[\s._-]+)(?<rest>.+)$");
                if (prefixed.Success && prefixed.Groups["code"].Value.Equals(code, StringComparison.OrdinalIgnoreCase))
                    title = prefixed.Groups["rest"].Value.Trim();
            }
            return string.IsNullOrWhiteSpace(title) ? Name.Trim() : title;
        }
    }

    public string Note => string.Join(" · ", BracketNote.Matches(Name)
        .Select(match => match.Groups[1].Value.Trim())
        .Where(value => value.Length > 0));

    public string Subtitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Note))
                return Note;
            if (!IsAutomatic)
                return "";
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en"
                ? "Bypasses jammers • Gemini works"
                : "Обходит глушилки • Работает Gemini";
        }
    }

    public string? ResolvedCountryCode
    {
        get
        {
            if (IsAutomatic)
                return null;
            var code = CountryCode.ToUpperInvariant();
            if (code is "UK")
                code = "GB";
            if (code.Length == 2 && code.All(char.IsAsciiLetter))
                return code;
            var bare = BracketNote.Replace(Name, " ");
            var match = Regex.Match(bare, @"(?i)(?:^|\s)(?<code>DE|NL|FI|SE|FR|GB|UK|US|PL|RU|CH|AT|CZ|BG|NO|EE|LV|LT|RO)(?:\s|$)");
            if (!match.Success)
                return null;
            var leading = match.Groups["code"].Value.ToUpperInvariant();
            return leading == "UK" ? "GB" : leading;
        }
    }
    public string QualityText => IsAutomatic
        ? "Автовыбор"
        : QualityCheckedAt is null
            ? "Не проверено"
            : IsReachable && LatencyMs is not null
                ? $"{LatencyMs} мс"
                : "Недоступен";
    public string QualityHint => IsAutomatic
        ? "Рекомендуем оптимальный доступный маршрут"
        : QualityCheckedAt is null
            ? "Нажмите проверить для замера"
            : IsReachable
                ? "Доступен"
                : "Нет ответа";
    public string FlagAsset => IsAutomatic
        ? "Assets/BrandMarkCompact.png"
        : $"Assets/Flags/{(ResolvedCountryCode is { } code && KnownFlagCodes.Contains(code) ? code : "WORLD")}.svg";

    public bool ShowFlagImage => !IsAutomatic;
    public bool CanPin => !IsAutomatic;
    public bool IsNotPinned => !IsPinned;
    public string PinToolTip => IsPinned ? "Открепить сервер" : "Закрепить сервер";

    private static readonly HashSet<string> KnownFlagCodes =
    [
        "DE", "NL", "FI", "SE", "FR", "GB", "US", "PL", "RU", "CH", "AT", "CZ",
        "BG", "NO", "EE", "LV", "LT", "RO"
    ];

    private static readonly Regex BracketNote = new(@"\[([^\[\]]*)\]", RegexOptions.Compiled);
    private static readonly Regex SpaceRun = new(@"\s+", RegexOptions.Compiled);

    private static string StripRegionalIndicator(string value)
    {
        var runes = value.EnumerateRunes().ToArray();
        if (runes.Length >= 2 &&
            runes[0].Value is >= 0x1F1E6 and <= 0x1F1FF &&
            runes[1].Value is >= 0x1F1E6 and <= 0x1F1FF)
            return string.Concat(runes.Skip(2).Select(rune => rune.ToString())).Trim();
        return value;
    }

    private static string FlagEmoji(string code) =>
        string.Concat(code.ToUpperInvariant().Select(letter => char.ConvertFromUtf32(0x1F1E6 + letter - 'A')));
}

public sealed record SubscriptionNode(
    string Id,
    string Name,
    string Protocol,
    string? Address,
    int? Port,
    string? Transport,
    string? Security,
    string CountryCode,
    string? RawUri = null,
    string? OutboundJson = null)
{
    public string DisplayName
    {
        get
        {
            var value = Name.Trim();
            var codePoints = value.EnumerateRunes().ToArray();
            if (codePoints.Length >= 2 &&
                codePoints[0].Value is >= 0x1F1E6 and <= 0x1F1FF &&
                codePoints[1].Value is >= 0x1F1E6 and <= 0x1F1FF)
            {
                value = string.Concat(codePoints.Skip(2).Select(rune => rune.ToString())).Trim();
            }
            return string.IsNullOrWhiteSpace(value) ? Name.Trim() : value;
        }
    }

    public string TechnicalSummary => string.Join(" • ", new[] { Protocol, Transport, Security }
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value!.ToUpperInvariant())
        .Distinct(StringComparer.OrdinalIgnoreCase));
}

public enum VpnConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Disconnecting,
    Error
}

public enum VpnConnectionMode
{
    Tun = 0,   // system-level TUN adapter (current default)
    Proxy = 1  // SOCKS5 local proxy at 127.0.0.1:10808
}

public sealed record TunnelEnvelope(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("command")] string Command,
    [property: JsonPropertyName("payload")] string? Payload = null);

public sealed record TunnelResponse(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("state")] string State,
    [property: JsonPropertyName("message")] string? Message = null);
