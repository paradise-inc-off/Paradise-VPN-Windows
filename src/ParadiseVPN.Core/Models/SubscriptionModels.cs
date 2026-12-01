using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParadiseVPN.Core.Models;

public sealed record SubscriptionEnvelope
{
    [JsonPropertyName("has_subscription")] public bool HasSubscription { get; init; }
    [JsonPropertyName("subscription")] public SubscriptionInfo? Subscription { get; init; }
}

public sealed record PurchaseOptions
{
    [JsonPropertyName("tariffs")] public IReadOnlyList<PurchaseTariff> Tariffs { get; init; } = [];
}

public sealed record PurchaseTariff
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "Paradise";
    [JsonPropertyName("description")] public string Description { get; init; } = "";
    [JsonPropertyName("device_limit")] public int DeviceLimit { get; init; }
    [JsonPropertyName("is_available")] public bool IsAvailable { get; init; } = true;
    [JsonPropertyName("periods")] public IReadOnlyList<PurchasePeriod> Periods { get; init; } = [];
}

public sealed record PurchasePeriod
{
    [JsonPropertyName("days")] public int Days { get; init; }
    [JsonPropertyName("price_kopeks")] public long PriceKopeks { get; init; }
}

public sealed record SubscriptionInfo
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("status")] public string? Status { get; init; }
    [JsonPropertyName("is_trial")] public bool IsTrial { get; init; }
    [JsonPropertyName("start_date")] public DateTimeOffset? StartDate { get; init; }
    [JsonPropertyName("end_date")] public DateTimeOffset? EndDate { get; init; }
    [JsonPropertyName("days_left")] public int DaysLeft { get; init; }
    [JsonPropertyName("hours_left")] public int HoursLeft { get; init; }
    [JsonPropertyName("minutes_left")] public int MinutesLeft { get; init; }
    [JsonPropertyName("time_left_display")] public string? TimeLeftDisplay { get; init; }
    [JsonPropertyName("traffic_limit_gb")] public decimal? TrafficLimitGb { get; init; }
    [JsonPropertyName("traffic_used_gb")] public decimal? TrafficUsedGb { get; init; }
    [JsonPropertyName("traffic_used_percent")] public decimal? TrafficPercent { get; init; }
    [JsonPropertyName("device_limit")] public int DeviceLimit { get; init; }
    [JsonPropertyName("servers")] public IReadOnlyList<ServerInfo> Servers { get; init; } = [];
    [JsonPropertyName("autopay_enabled")] public bool AutopayEnabled { get; init; }
    [JsonPropertyName("autopay_days_before")] public int AutopayDaysBefore { get; init; } = 3;
    [JsonPropertyName("subscription_url")] public string? SubscriptionUrl { get; init; }
    [JsonPropertyName("is_active")] public bool IsActive { get; init; }
    [JsonPropertyName("is_expired")] public bool IsExpired { get; init; }
    [JsonPropertyName("tariff_id")] public long? TariffId { get; init; }
    [JsonPropertyName("tariff_name")] public string? TariffName { get; init; }
}

public sealed record ServerInfo
{
    [JsonPropertyName("uuid")] public string? Uuid { get; init; }
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("country_code")] public string? CountryCode { get; init; }
}

public sealed record ConnectionLinkResponse
{
    [JsonPropertyName("subscription_url")] public string? SubscriptionUrl { get; init; }
    [JsonPropertyName("url")] public string? Url { get; init; }

    [JsonIgnore] public string? EffectiveUrl => SubscriptionUrl ?? Url;
}

public sealed record DeviceInfo
{
    [JsonPropertyName("hwid")] public string Hwid { get; init; } = "";
    [JsonPropertyName("local_name")] public string? DeviceName { get; init; }
    [JsonPropertyName("device_model")] public string? DeviceModel { get; init; }
    [JsonPropertyName("platform")] public string? DeviceOs { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }

    [JsonIgnore] public string DisplayName => DeviceName ?? DeviceModel ?? LocalizedText.Get("Windows-устройство", "Windows device");
}

public sealed record DeviceListResponse
{
    [JsonPropertyName("devices")] public IReadOnlyList<DeviceInfo> Devices { get; init; } = [];
    [JsonPropertyName("total")] public int Total { get; init; }
    [JsonPropertyName("device_limit")] public int Limit { get; init; }
}

public sealed record BalanceInfo
{
    [JsonPropertyName("balance_kopeks")] public long BalanceKopeks { get; init; }
    [JsonPropertyName("balance_rubles")] public decimal BalanceRubles { get; init; }
    [JsonPropertyName("currency")] public string? Currency { get; init; }
}

public sealed record RenewalOption
{
    [JsonPropertyName("period_days")] public int PeriodDays { get; init; }
    [JsonPropertyName("price_kopeks")] public long PriceKopeks { get; init; }
    [JsonPropertyName("price_rubles")] public decimal PriceRubles { get; init; }
    [JsonPropertyName("discount_percent")] public decimal DiscountPercent { get; init; }
    [JsonPropertyName("original_price_kopeks")] public long? OriginalPriceKopeks { get; init; }

    [JsonIgnore] public string PeriodLabel => PeriodDays switch
    {
        7 => LocalizedText.Get("7 дней", "7 days"),
        14 => LocalizedText.Get("14 дней", "14 days"),
        30 or 31 => LocalizedText.Get("1 месяц", "1 month"),
        60 or 61 or 62 => LocalizedText.Get("2 месяца", "2 months"),
        90 or 91 or 92 => LocalizedText.Get("3 месяца", "3 months"),
        180 or 181 or 182 or 183 => LocalizedText.Get("6 месяцев", "6 months"),
        360 or 365 or 366 => LocalizedText.Get("12 месяцев", "12 months"),
        _ => LocalizedText.Get($"{PeriodDays} дней", $"{PeriodDays} days")
    };

    [JsonIgnore] public int BillingMonths => PeriodDays switch
    {
        <= 31 => 1,
        <= 62 => 2,
        <= 92 => 3,
        <= 183 => 6,
        _ => 12
    };

    public long DeviceSurchargeKopeks(int extraDevices)
    {
        if (extraDevices <= 0)
            return 0;
        // 100 ₽ per extra device per 30 days. Periods of a month or longer bill whole months.
        var dayUnits = PeriodDays < 28 ? PeriodDays : BillingMonths * 30;
        return extraDevices * 10_000L * dayUnits / 30;
    }

    [JsonIgnore] public long TotalKopeks => PriceKopeks > 0 ? PriceKopeks : (long)Math.Round(PriceRubles * 100m);
    [JsonIgnore] public string PriceLabel => FormatRub(TotalKopeks);
    [JsonIgnore] public string DiscountLabel => DiscountPercent > 0 ? $"−{DiscountPercent:0.#}%" : "";

    public static string FormatRub(long kopeks) =>
        (kopeks / 100m).ToString("N2", CultureInfo.GetCultureInfo("ru-RU")) + " ₽";
}

public sealed record RenewalResult
{
    [JsonPropertyName("message")] public string? Message { get; init; }
    [JsonPropertyName("new_end_date")] public DateTimeOffset? NewEndDate { get; init; }
    [JsonPropertyName("amount_paid_kopeks")] public long AmountPaidKopeks { get; init; }
}

public sealed record PaymentOption
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("description")] public string? Description { get; init; }
}

public sealed record PaymentMethodInfo
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("description")] public string? Description { get; init; }
    [JsonPropertyName("min_amount_kopeks")] public long MinAmountKopeks { get; init; }
    [JsonPropertyName("max_amount_kopeks")] public long MaxAmountKopeks { get; init; }
    [JsonPropertyName("is_available")] public bool IsAvailable { get; init; } = true;
    [JsonPropertyName("options")] public IReadOnlyList<PaymentOption>? Options { get; init; }
    [JsonPropertyName("quick_amounts")] public IReadOnlyList<long>? QuickAmountsKopeks { get; init; }
    [JsonPropertyName("open_url_direct")] public bool OpenUrlDirect { get; init; }

    [JsonIgnore] public IReadOnlyList<PaymentOption> SafeOptions => Options ?? [];
    [JsonIgnore] public bool IsTelegramStars =>
        Id.Contains("telegram", StringComparison.OrdinalIgnoreCase) ||
        Name.Contains("telegram", StringComparison.OrdinalIgnoreCase) ||
        Id.Contains("stars", StringComparison.OrdinalIgnoreCase) ||
        Name.Contains("stars", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsYooKassa =>
        Id.Contains("yookassa", StringComparison.OrdinalIgnoreCase) ||
        Id.Contains("yoo", StringComparison.OrdinalIgnoreCase) ||
        Name.Contains("yookassa", StringComparison.OrdinalIgnoreCase) ||
        Name.Contains("yoo", StringComparison.OrdinalIgnoreCase) ||
        Name.Contains("юкасса", StringComparison.OrdinalIgnoreCase);
}

public sealed record TopUpInfo
{
    [JsonPropertyName("payment_id")] public string PaymentId { get; init; } = "";
    [JsonPropertyName("payment_url")] public string PaymentUrl { get; init; } = "";
    [JsonPropertyName("amount_kopeks")] public long AmountKopeks { get; init; }
    [JsonPropertyName("amount_rubles")] public decimal AmountRubles { get; init; }
    [JsonPropertyName("status")] public string? Status { get; init; }
    [JsonPropertyName("expires_at")] public DateTimeOffset? ExpiresAt { get; init; }
}

public sealed record ReferralInfo
{
    [JsonPropertyName("referral_code")] public string ReferralCode { get; init; } = "";
    [JsonPropertyName("referral_link")] public string ReferralLink { get; init; } = "";
    [JsonPropertyName("bot_referral_link")] public string? BotReferralLink { get; init; }
    [JsonPropertyName("total_referrals")] public int TotalReferrals { get; init; }
    [JsonPropertyName("active_referrals")] public int ActiveReferrals { get; init; }
    [JsonPropertyName("total_earnings_rubles")] public decimal TotalEarningsRubles { get; init; }
    [JsonPropertyName("commission_percent")] public decimal CommissionPercent { get; init; }
    [JsonPropertyName("available_balance_rubles")] public decimal AvailableBalanceRubles { get; init; }
}

public sealed record GiftConfig
{
    [JsonPropertyName("is_enabled")] public bool Enabled { get; init; }
    [JsonPropertyName("tariffs")] public IReadOnlyList<System.Text.Json.JsonElement> Tariffs { get; init; } = [];
    [JsonPropertyName("payment_methods")] public IReadOnlyList<System.Text.Json.JsonElement> PaymentMethods { get; init; } = [];
    [JsonPropertyName("balance_kopeks")] public long BalanceKopeks { get; init; }
    [JsonPropertyName("currency_symbol")] public string? CurrencySymbol { get; init; }
    [JsonPropertyName("promo_group_name")] public string? PromoGroupName { get; init; }
    [JsonPropertyName("active_discount_percent")] public decimal? ActiveDiscountPercent { get; init; }

    [JsonIgnore] public int TariffCount => Tariffs?.Count ?? 0;
    [JsonIgnore] public int PaymentMethodCount => PaymentMethods?.Count ?? 0;
}

public sealed record TrialInfo
{
    [JsonPropertyName("is_available")] public bool IsAvailable { get; init; }
    [JsonPropertyName("duration_days")] public int DurationDays { get; init; }
    [JsonPropertyName("traffic_limit_gb")] public decimal TrafficLimitGb { get; init; }
    [JsonPropertyName("device_limit")] public int DeviceLimit { get; init; }
    [JsonPropertyName("requires_payment")] public bool RequiresPayment { get; init; }
    [JsonPropertyName("price_kopeks")] public long PriceKopeks { get; init; }
    [JsonPropertyName("price_rubles")] public decimal PriceRubles { get; init; }
    [JsonPropertyName("reason_unavailable")] public string? ReasonUnavailable { get; init; }
}

public sealed record TicketInfo
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("status")] public string Status { get; init; } = "";
    [JsonPropertyName("priority")] public string? Priority { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }
    [JsonPropertyName("updated_at")] public DateTimeOffset? UpdatedAt { get; init; }
    [JsonPropertyName("messages_count")] public int MessagesCount { get; init; }

    [JsonIgnore] public string StatusLabel => Status.ToLowerInvariant() switch
    {
        "open" => LocalizedText.Get("Открыт", "Open"),
        "answered" => LocalizedText.Get("Есть ответ", "Answered"),
        "closed" => LocalizedText.Get("Закрыт", "Closed"),
        _ => Status
    };
    [JsonIgnore] public string MessagesLabel => LocalizedText.IsEnglish
        ? $"{MessagesCount} {(MessagesCount == 1 ? "message" : "messages")}"
        : MessagesCount switch
        {
            1 => "1 сообщение",
            >= 2 and <= 4 => $"{MessagesCount} сообщения",
            _ => $"{MessagesCount} сообщений"
        };
}

public sealed record TicketListResponse
{
    [JsonPropertyName("items")] public IReadOnlyList<TicketInfo> Items { get; init; } = [];
    [JsonPropertyName("total")] public int Total { get; init; }
    [JsonPropertyName("page")] public int Page { get; init; }
    [JsonPropertyName("pages")] public int Pages { get; init; }
}

public sealed record TicketMessageInfo
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("message_text")] public string MessageText { get; init; } = "";
    [JsonPropertyName("message")] public string? MessageFallback { get; init; }
    [JsonPropertyName("is_from_admin")] public bool IsFromAdmin { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }

    [JsonIgnore] public string DisplayText => string.IsNullOrWhiteSpace(MessageText) ? MessageFallback ?? "" : MessageText;
    [JsonIgnore] public string AuthorLabel => IsFromAdmin
        ? LocalizedText.Get("Поддержка Paradise", "Paradise Support")
        : LocalizedText.Get("Вы", "You");
}

public sealed record TicketDetailInfo
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("status")] public string Status { get; init; } = "";
    [JsonPropertyName("priority")] public string? Priority { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }
    [JsonPropertyName("updated_at")] public DateTimeOffset? UpdatedAt { get; init; }
    [JsonPropertyName("is_reply_blocked")] public bool IsReplyBlocked { get; init; }
    [JsonPropertyName("messages")] public IReadOnlyList<TicketMessageInfo>? Messages { get; init; }

    [JsonIgnore] public IReadOnlyList<TicketMessageInfo> SafeMessages => Messages ?? [];
}

public sealed record ActionMessage
{
    [JsonPropertyName("message")] public string? Message { get; init; }
    [JsonPropertyName("success")] public bool Success { get; init; }
    [JsonPropertyName("local_name")] public string? LocalName { get; init; }
    [JsonPropertyName("tariff_name")] public string? TariffName { get; init; }
    [JsonPropertyName("period_days")] public int? PeriodDays { get; init; }
}

public sealed record AutopayResult
{
    [JsonPropertyName("autopay_enabled")] public bool Enabled { get; init; }
    [JsonPropertyName("autopay_days_before")] public int DaysBefore { get; init; } = 3;
}

public sealed record UserGiftItem
{
    [JsonPropertyName("id")] public long Id { get; init; }
    [JsonPropertyName("token")] public string? Token { get; init; }
    [JsonPropertyName("code")] public string? RawCode { get; init; }
    [JsonIgnore] public string Code => RawCode ?? Token ?? "";
    [JsonPropertyName("tariff_id")] public long TariffId { get; init; }
    [JsonPropertyName("tariff_name")] public string TariffName { get; init; } = "Базовый";
    [JsonPropertyName("period_days")] public int PeriodDays { get; init; }
    [JsonPropertyName("device_limit")] public int DeviceLimit { get; init; } = 5;
    [JsonPropertyName("status")] public string Status { get; init; } = "active";
    [JsonPropertyName("gift_recipient_value")] public string? GiftRecipientValue { get; init; }
    [JsonPropertyName("gift_message")] public string? GiftMessage { get; init; }
    [JsonPropertyName("activated_by_username")] public string? ActivatedByUsername { get; init; }
    [JsonPropertyName("created_at")] public DateTimeOffset? CreatedAt { get; init; }
    [JsonPropertyName("activated_at")] public DateTimeOffset? ActivatedAt { get; init; }

    [JsonIgnore] public string PeriodLabel => PeriodDays switch
    {
        14 => LocalizedText.Get("2 недели", "2 weeks"),
        30 => LocalizedText.Get("1 месяц", "1 month"),
        60 => LocalizedText.Get("2 месяца", "2 months"),
        90 => LocalizedText.Get("3 месяца", "3 months"),
        180 => LocalizedText.Get("6 месяцев", "6 months"),
        365 or 360 => LocalizedText.Get("12 месяцев", "12 months"),
        _ => $"{PeriodDays} {LocalizedText.Get("дн.", "days")}"
    };

    [JsonIgnore] public string StatusLabel => Status.ToLowerInvariant() switch
    {
        "active" or "new" or "created" or "delivered" or "pending" or "pending_activation" => LocalizedText.Get("Активен", "Active"),
        "activated" or "used" => LocalizedText.Get("Активирован", "Activated"),
        "expired" => LocalizedText.Get("Истёк", "Expired"),
        _ => Status
    };

    [JsonIgnore] public string Description => string.IsNullOrWhiteSpace(TariffName)
        ? PeriodLabel
        : $"{PeriodLabel} · {TariffName}";

    [JsonIgnore] public bool IsActive => Status.Equals("active", StringComparison.OrdinalIgnoreCase) ||
                                         Status.Equals("new", StringComparison.OrdinalIgnoreCase) ||
                                         Status.Equals("created", StringComparison.OrdinalIgnoreCase) ||
                                         Status.Equals("delivered", StringComparison.OrdinalIgnoreCase) ||
                                         Status.Equals("pending", StringComparison.OrdinalIgnoreCase) ||
                                         Status.Equals("pending_activation", StringComparison.OrdinalIgnoreCase);
}

public sealed record GiftListResponse
{
    [JsonPropertyName("items")] public IReadOnlyList<UserGiftItem> Items { get; init; } = [];
    [JsonPropertyName("total")] public int Total { get; init; }
}

public sealed record GiftBuyResponse
{
    [JsonPropertyName("status")] public string? Status { get; init; }
    [JsonPropertyName("purchase_token")] public string? PurchaseToken { get; init; }
    [JsonPropertyName("code")] public string? Code { get; init; }
    [JsonPropertyName("message")] public string? Message { get; init; }
    [JsonPropertyName("payment_url")] public string? PaymentUrl { get; init; }
    [JsonPropertyName("warning")] public string? Warning { get; init; }

    [JsonIgnore] public string EffectiveCode => Code ?? PurchaseToken ?? "";
    [JsonIgnore] public bool IsSuccess => Status is "ok" or "created" or "paid" || !string.IsNullOrEmpty(EffectiveCode) || !string.IsNullOrEmpty(PaymentUrl);
}

public sealed record GiftPeriodOption
{
    public int PeriodDays { get; init; }
    public string PeriodLabel { get; init; } = "";
    public decimal PriceRubles { get; init; }
    public string PriceFormatted => $"{PriceRubles:N2} ₽";
}

public sealed record DevicePriceResponse
{
    [JsonPropertyName("available")] public bool Available { get; init; } = true;
    [JsonPropertyName("reason")] public string? Reason { get; init; }
    [JsonPropertyName("devices")] public int Devices { get; init; } = 1;
    [JsonPropertyName("price_per_device_kopeks")] public long PricePerDeviceKopeks { get; init; }
    [JsonPropertyName("slot_price_kopeks")] public long SlotPriceKopeks { get; init; }
    [JsonPropertyName("price_per_device_rubles")] public decimal PricePerDeviceRubles { get; init; }
    [JsonPropertyName("price_per_device")] public decimal PricePerDevice { get; init; }
    [JsonPropertyName("per_device_price")] public decimal PerDevicePrice { get; init; }
    [JsonPropertyName("price_per_slot")] public decimal PricePerSlot { get; init; }
    [JsonPropertyName("slot_price")] public decimal SlotPrice { get; init; }
    [JsonPropertyName("price_per_device_label")] public string? PricePerDeviceLabel { get; init; }
    [JsonPropertyName("total_price_kopeks")] public long TotalPriceKopeks { get; init; }
    [JsonPropertyName("price_kopeks")] public long PriceKopeks { get; init; }
    [JsonPropertyName("amount_kopeks")] public long AmountKopeks { get; init; }
    [JsonPropertyName("cost_kopeks")] public long CostKopeks { get; init; }
    [JsonPropertyName("total_kopeks")] public long TotalKopeks { get; init; }
    [JsonPropertyName("price_rubles")] public decimal PriceRubles { get; init; }
    [JsonPropertyName("amount_rubles")] public decimal AmountRubles { get; init; }
    [JsonPropertyName("cost_rubles")] public decimal CostRubles { get; init; }
    [JsonPropertyName("total_price_rubles")] public decimal TotalPriceRubles { get; init; }
    [JsonPropertyName("price")] public decimal Price { get; init; }
    [JsonPropertyName("cost")] public decimal Cost { get; init; }
    [JsonPropertyName("amount")] public decimal Amount { get; init; }
    [JsonPropertyName("total_price")] public decimal TotalPrice { get; init; }
    [JsonPropertyName("final_price")] public decimal FinalPrice { get; init; }
    [JsonPropertyName("total_price_label")] public string? TotalPriceLabel { get; init; }
    [JsonPropertyName("current_device_limit")] public int CurrentDeviceLimit { get; init; } = 10;
    [JsonPropertyName("max_device_limit")] public int MaxDeviceLimit { get; init; } = 50;
    [JsonPropertyName("can_add")] public int CanAdd { get; init; }
    [JsonPropertyName("days_left")] public int DaysLeft { get; init; }

    public static DevicePriceResponse FromCabinet(JsonElement root, int requestedDevices)
    {
        var count = Math.Max(1, requestedDevices);
        if (root.ValueKind != JsonValueKind.Object)
            return new DevicePriceResponse { Devices = count, Available = true };

        var explicitKopeks = FirstLong(root, "price_kopeks", "amount_kopeks", "cost_kopeks", "total_price_kopeks", "total_kopeks");
        var explicitRubles = FirstDecimal(root, "price_rubles", "amount_rubles", "cost_rubles", "total_price_rubles", "price", "cost", "amount", "total_price", "final_price");
        var perDeviceRubles = FirstDecimal(root, "price_per_device_rubles", "price_per_device", "per_device_price", "price_per_slot", "slot_price");
        var perDeviceKopeks = FirstLong(root, "price_per_device_kopeks", "slot_price_kopeks")
            ?? (perDeviceRubles is > 0 ? (long)Math.Round(perDeviceRubles.Value * 100m) : (long?)null);
        var days = FirstInt(root, "days_remaining", "days", "period_days", "days_left") ?? 0;

        var finalKopeks = explicitKopeks is > 0 ? explicitKopeks.Value
            : explicitRubles is > 0 ? (long)Math.Round(explicitRubles.Value * 100m)
            : perDeviceKopeks is > 0 ? perDeviceKopeks.Value * count
            : 0L;
        var finalPerDevice = perDeviceKopeks is > 0
            ? perDeviceKopeks.Value
            : count > 0 && finalKopeks > 0 ? finalKopeks / count : 0L;

        // price_kopeks is sometimes the price of a single slot, while the
        // multiplied total arrives in another field or only after * count.
        if (count > 1 && finalPerDevice > 0 && finalKopeks > 0 && finalKopeks < finalPerDevice * count * 8 / 10)
            finalKopeks = finalPerDevice * count;
        if (finalPerDevice <= 0 && finalKopeks > 0)
            finalPerDevice = finalKopeks / count;

        var canAdd = FirstInt(root, "can_add") ?? 0;
        var maxLimit = FirstInt(root, "max_device_limit") ?? 0;
        if (canAdd <= 0 && maxLimit > 0)
        {
            var current = FirstInt(root, "current_device_limit") ?? 0;
            canAdd = Math.Max(0, maxLimit - current);
        }

        return new DevicePriceResponse
        {
            Available = !root.TryGetProperty("available", out var available) || available.ValueKind != JsonValueKind.False,
            Devices = FirstInt(root, "devices") ?? count,
            PriceKopeks = finalKopeks,
            PricePerDeviceKopeks = finalPerDevice,
            DaysLeft = days,
            CanAdd = canAdd,
            CurrentDeviceLimit = FirstInt(root, "current_device_limit") ?? 0,
            MaxDeviceLimit = maxLimit
        };
    }

    private static long? FirstLong(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryNumber(root, name, out var number) && number > 0)
                return (long)Math.Round(number);
        }
        return null;
    }

    private static decimal? FirstDecimal(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryNumber(root, name, out var number) && number > 0)
                return number;
        }
        return null;
    }

    private static int? FirstInt(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (TryNumber(root, name, out var number) && number >= 0)
                return (int)Math.Round(number);
        }
        return null;
    }

    private static bool TryNumber(JsonElement root, string name, out decimal number)
    {
        number = 0;
        if (!root.TryGetProperty(name, out var value))
            return false;
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return value.TryGetDecimal(out number);
            case JsonValueKind.String:
                var text = value.GetString()?.Trim().Replace(" ", "").Replace("₽", "");
                return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out number)
                    || decimal.TryParse(text, NumberStyles.Number, CultureInfo.GetCultureInfo("ru-RU"), out number);
            default:
                return false;
        }
    }

    [JsonIgnore] public long EffectiveTotalKopeks => FirstPositive(
        PriceKopeks, AmountKopeks, CostKopeks, TotalPriceKopeks, TotalKopeks,
        ToKopeks(PriceRubles), ToKopeks(AmountRubles), ToKopeks(CostRubles),
        ToKopeks(TotalPriceRubles), ToKopeks(Price), ToKopeks(Cost),
        ToKopeks(Amount), ToKopeks(TotalPrice), ToKopeks(FinalPrice));
    [JsonIgnore] public long EffectivePerDeviceKopeks => FirstPositive(
        PricePerDeviceKopeks, SlotPriceKopeks, ToKopeks(PricePerDeviceRubles),
        ToKopeks(PricePerDevice), ToKopeks(PerDevicePrice), ToKopeks(PricePerSlot), ToKopeks(SlotPrice));

    private static long ToKopeks(decimal rubles) => rubles > 0 ? (long)Math.Round(rubles * 100m) : 0;
    private static long FirstPositive(params long[] values) => values.FirstOrDefault(value => value > 0);
}

public sealed record DeviceReductionInfo
{
    [JsonPropertyName("available")] public bool Available { get; init; } = true;
    [JsonPropertyName("reason")] public string? Reason { get; init; }
    [JsonPropertyName("current_device_limit")] public int CurrentDeviceLimit { get; init; } = 10;
    [JsonPropertyName("min_device_limit")] public int MinDeviceLimit { get; init; } = 5;
    [JsonPropertyName("can_reduce")] public bool CanReduce { get; init; }
    [JsonPropertyName("connected_devices_count")] public int ConnectedDevicesCount { get; init; }
}

public sealed record DevicePurchaseResult
{
    [JsonPropertyName("success")] public bool Success { get; init; } = true;
    [JsonPropertyName("message")] public string? Message { get; init; }
    [JsonPropertyName("devices_added")] public int DevicesAdded { get; init; }
    [JsonPropertyName("new_device_limit")] public int NewDeviceLimit { get; init; }
    [JsonPropertyName("price_kopeks")] public long PriceKopeks { get; init; }
    [JsonPropertyName("price_label")] public string? PriceLabel { get; init; }
    [JsonPropertyName("balance_kopeks")] public long BalanceKopeks { get; init; }
    [JsonPropertyName("balance_label")] public string? BalanceLabel { get; init; }
}

public sealed record DeviceReduceResult
{
    [JsonPropertyName("success")] public bool Success { get; init; } = true;
    [JsonPropertyName("message")] public string? Message { get; init; }
    [JsonPropertyName("old_device_limit")] public int OldDeviceLimit { get; init; }
    [JsonPropertyName("new_device_limit")] public int NewDeviceLimit { get; init; }
}

public sealed record DeviceLimitPricing
{
    [JsonPropertyName("current_limit")] public int CurrentLimit { get; init; } = 10;
    [JsonPropertyName("min_limit")] public int MinLimit { get; init; } = 5;
    [JsonPropertyName("connected_count")] public int ConnectedCount { get; init; }
    [JsonPropertyName("price_per_device_rubles")] public decimal PricePerDeviceRubles { get; init; } = 93m;
    [JsonPropertyName("remaining_days")] public int RemainingDays { get; init; } = 28;
}

public sealed record AppUpdateInfo
{
    public bool HasUpdate { get; init; }
    public string CurrentVersion { get; init; } = "";
    public string LatestVersion { get; init; } = "";
    public string ReleaseTitle { get; init; } = "";
    public string ReleaseNotes { get; init; } = "";
    public string DownloadUrl { get; init; } = "";
    public string HtmlUrl { get; init; } = "";
    public DateTimeOffset? PublishedAt { get; init; }
}

internal static class LocalizedText
{
    public static bool IsEnglish => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";
    public static string Get(string russian, string english) => IsEnglish ? english : russian;
}
