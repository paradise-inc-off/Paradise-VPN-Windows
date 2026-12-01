using System.Text.Json.Serialization;

namespace ParadiseVPN.Core.Models;

public sealed record LoginRequest(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("password")] string Password);

public sealed record RefreshRequest(
    [property: JsonPropertyName("refresh_token")] string RefreshToken);

public sealed record UserProfile
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("telegram_id")] public long? TelegramId { get; init; }
    [JsonPropertyName("username")] public string? Username { get; init; }
    [JsonPropertyName("first_name")] public string? FirstName { get; init; }
    [JsonPropertyName("last_name")] public string? LastName { get; init; }
    [JsonPropertyName("email")] public string? Email { get; init; }
    [JsonPropertyName("email_verified")] public bool EmailVerified { get; init; }
    [JsonPropertyName("balance_kopeks")] public long BalanceKopeks { get; init; }
    [JsonPropertyName("balance_rubles")] public decimal BalanceRubles { get; init; }
    [JsonPropertyName("referral_code")] public string? ReferralCode { get; init; }
    [JsonPropertyName("language")] public string? Language { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }
    [JsonPropertyName("auth_type")] public string? AuthType { get; init; }

    [JsonIgnore]
    public string DisplayName =>
        string.Join(' ', new[] { FirstName, LastName }.Where(value => !string.IsNullOrWhiteSpace(value))) is { Length: > 0 } name
            ? name
            : Email ?? Username ?? "Пользователь";
}

public sealed record AuthResponse
{
    [JsonPropertyName("access_token")] public string AccessToken { get; init; } = "";
    [JsonPropertyName("refresh_token")] public string RefreshToken { get; init; } = "";
    [JsonPropertyName("expires_in")] public int ExpiresIn { get; init; }
    [JsonPropertyName("user")] public UserProfile? User { get; init; }
}

public sealed record TelegramDeepLink(string Token, Uri Uri);

public sealed record StoredSession(string AccessToken, string RefreshToken);

public sealed record RegisterResponse
{
    [JsonPropertyName("message")] public string Message { get; init; } = "";
    [JsonPropertyName("email")] public string Email { get; init; } = "";
    [JsonPropertyName("requires_verification")] public bool RequiresVerification { get; init; } = true;
}

public sealed record LegalConsent
{
    [JsonPropertyName("required")] public bool Required { get; init; }
    [JsonPropertyName("prechecked")] public bool Prechecked { get; init; }
    [JsonPropertyName("documents")] public IReadOnlyList<string>? Documents { get; init; }

    [JsonIgnore] public IReadOnlyList<string> SafeDocuments => Documents ?? [];
}
