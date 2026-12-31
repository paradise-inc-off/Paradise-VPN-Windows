using System.Text.Json;
using ParadiseVPN.App.ViewModels;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.App;

internal static class UiSnapshot
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static string State(MainViewModel vm, bool dark, bool useSystemAccent, string systemAccent)
    {
        var selectedId = vm.SelectedLocation?.Id ?? "auto";
        var payload = new
        {
            type = "state",
            state = new
            {
                dark,
                useSystemAccent,
                systemAccent,
                english = AppLanguage.IsEnglish,
                screen = vm.ShowSplash ? "splash" : vm.ShowOnboarding ? "onboarding" : vm.ShowLogin ? "login" : "shell",
                busy = vm.IsBusy,
                error = vm.HasError ? vm.ErrorMessage : "",
                success = vm.HasSuccess ? vm.SuccessMessage : "",
                connection = new
                {
                    state = vm.ConnectionState.ToString(),
                    title = vm.ConnectionTitle,
                    subtitle = vm.ConnectionSubtitle,
                    badge = vm.ConnectionBadge,
                    action = vm.ConnectionAction,
                    duration = vm.ConnectionDurationText,
                    download = vm.LiveDownloadText,
                    upload = vm.LiveUploadText,
                    session = vm.SessionTrafficText,
                    tun = vm.IsTunMode,
                    modeLabel = vm.VpnModeLabel,
                    connected = vm.IsConnected,
                    transitioning = vm.IsConnectionTransitioning,
                    canConnect = vm.CanUseVpn,
                    blockedReason = vm.CanUseVpn ? "" : vm.VpnAccessReason
                },
                location = new
                {
                    id = selectedId,
                    name = vm.SelectedLocationName,
                    subtitle = vm.SelectedLocationSubtitle,
                    automatic = vm.SelectedLocation?.IsAutomatic == true,
                    flag = vm.SelectedLocationFlag,
                    flagSrc = WebFlag(vm.SelectedLocationFlagAsset),
                    flagHint = vm.SelectedLocation?.Name,
                    protocol = vm.SelectedLocationProtocol,
                    quality = vm.LocationQualityStatus
                },
                account = new
                {
                    name = vm.UserName,
                    email = vm.UserEmail,
                    balance = vm.BalanceText,
                    balanceKopeks = vm.BalanceKopeks,
                    tariff = vm.TariffName,
                    status = vm.SubscriptionStatus,
                    time = vm.SubscriptionTime,
                    traffic = vm.TrafficText,
                    devices = vm.DeviceUsage,
                    active = vm.IsSubscriptionActive,
                    hasSubscription = vm.HasSubscription,
                    activeLabel = vm.SubscriptionActiveLabel,
                    autopay = vm.AutopayEnabled,
                    autopayHint = vm.AutopaySubtitle,
                    trial = vm.TrialAvailable,
                    trialSummary = vm.TrialSummary,
                    referral = vm.ReferralSummary,
                    referralMetrics = vm.ReferralMetrics,
                    referralCode = vm.ReferralCode,
                    referralLink = vm.HasReferralLink,
                    subscriptionLink = vm.HasSubscriptionLink,
                    tickets = vm.TicketSummary,
                    gifts = vm.GiftSummary,
                    legal = vm.LegalConsentRequired,
                    legalChecked = vm.LegalConsentPrechecked,
                    locations = vm.LocationCountText
                },
                purchaseTariffs = vm.PurchaseTariffs.Select(t => new { id = t.Id, name = t.Name, description = t.Description, devices = t.DeviceLimit, periods = t.Periods.Select(p => new { days = p.Days, priceKopeks = p.PriceKopeks, price = RenewalOption.FormatRub(p.PriceKopeks) }) }),
                locations = vm.Locations.Where(_ => vm.CanUseVpn).Select(item => new
                {
                    id = item.Id,
                    name = item.DisplayTitle,
                    automatic = item.IsAutomatic,
                    flag = item.Flag,
                    flagSrc = WebFlag(item.FlagAsset),
                    flagHint = item.Name,
                    subtitle = item.Subtitle,
                    protocol = item.Protocol,
                    quality = item.QualityText,
                    hint = item.QualityHint,
                    latency = item.LatencyMs,
                    reachable = item.IsReachable && item.QualityCheckedAt is not null,
                    @checked = item.QualityCheckedAt is not null,
                    pinned = item.IsPinned,
                    canPin = item.CanPin,
                    selected = item.Id == selectedId
                }),
                renewals = vm.RenewalOptions.Select(item =>
                {
                    var extra = Math.Max(0, vm.CurrentDeviceLimit - vm.MinDeviceLimit);
                    var deviceKopeks = Math.Min(item.TotalKopeks, item.DeviceSurchargeKopeks(extra));
                    var tariffKopeks = item.TotalKopeks - deviceKopeks;
                    var split = extra > 0 && deviceKopeks > 0;
                    return new
                    {
                        days = item.PeriodDays,
                        label = item.PeriodLabel,
                        price = item.PriceLabel,
                        perMonth = item.BillingMonths > 1 ? RenewalOption.FormatRub(item.TotalKopeks / item.BillingMonths) + "/мес" : "",
                        tariffPrice = split ? RenewalOption.FormatRub(tariffKopeks) : item.PriceLabel,
                        devicePrice = split ? "+" + RenewalOption.FormatRub(deviceKopeks) : "",
                        extraDevices = split ? extra : 0
                    };
                }),
                devices = vm.Devices.Select(item => new { hwid = item.Hwid, name = item.DisplayName, os = item.DeviceOs ?? "" }),
                deviceShop = new
                {
                    add = vm.AddDeviceCount,
                    cost = vm.CalculatedAddCostFormatted,
                    subtitle = vm.DevicePricingSubtitle,
                    reduce = vm.ReduceDeviceTargetLimit,
                    current = vm.CurrentDeviceLimit,
                    min = vm.ReduceFloor,
                    maxAdd = vm.MaxAdditionalDeviceCount,
                    available = vm.DevicePurchaseAvailable,
                    enoughBalance = vm.HasEnoughBalanceForDevices,
                    loading = vm.IsDevicePriceLoading
                },
                payments = vm.PaymentMethods.Select(item => new { id = item.Id, name = item.Name, description = item.Description ?? "" }),
                paymentStatus = vm.PaymentStatusText,
                selectedPayment = vm.SelectedPaymentMethod?.Id ?? "",
                tickets = vm.Tickets.Select(item => new { id = item.Id, title = item.Title, status = item.StatusLabel, messages = item.MessagesLabel }),
                sessionHistory = vm.SessionHistoryEntries.Take(15).Select(item => new
                {
                    startedAt = item.StartedAt,
                    endedAt = item.EndedAt,
                    location = item.LocationName,
                    durationSeconds = (long)item.Duration.TotalSeconds,
                    downloadedBytes = item.DownloadedBytes,
                    uploadedBytes = item.UploadedBytes
                }),
                gifts = new
                {
                    tab = vm.GiftCurrentTab,
                    tariff = vm.GiftTariffName,
                    promo = vm.GiftPromoBannerText,
                    discount = vm.GiftDiscountText,
                    period = vm.SelectedGiftPeriodDays,
                    price = vm.SelectedGiftPriceFormatted,
                    button = vm.GiftBuyButtonText,
                    balancePay = vm.IsGiftPayFromBalance,
                    balanceLabel = vm.BalanceFromPayText,
                    enoughBalance = vm.BalanceKopeks >= (long)Math.Round(vm.SelectedGiftPriceRubles * 100m),
                    periods = vm.GiftPeriodOptions.Select(item => new { days = item.PeriodDays, label = item.PeriodLabel, price = item.PriceFormatted }),
                    mine = vm.MyGifts.Where(_ => vm.IsAuthenticated).Select(item => new { code = item.Code, description = item.Description, status = item.StatusLabel })
                },
                settings = new
                {
                    autoStart = vm.AutoStart,
                    refreshOnLaunch = vm.RefreshOnLaunch,
                    autoUpdates = vm.AutoCheckUpdates,
                    refreshHours = vm.RefreshIntervalHours,
                    dns = (int)vm.DnsProfile,
                    routing = vm.IsApplicationRoutingEnabled,
                    routingMode = (int)vm.ApplicationRoutingMode,
                    routingLabel = vm.ApplicationRoutingModeLabel,
                    routingSummary = vm.ApplicationRoutingSummary,
                    blockAdsAndTrackers = vm.BlockAdsAndTrackers,
                    fragmentation = new
                    {
                        enabled = vm.Fragmentation.Enabled,
                        packets = vm.Fragmentation.Packets,
                        length = vm.Fragmentation.Length,
                        interval = vm.Fragmentation.Interval
                    },
                    domainsEnabled = vm.IsDomainRoutingEnabled,
                    domainsWhitelist = vm.IsDomainWhitelist,
                    domains = vm.DomainRules,
                    domainsSummary = vm.DomainRoutingSummary,
                    appsSelectedCount = vm.RunningApplications.Count(item => item.IsSelected),
                    apps = vm.FilteredRunningApplications.Select(item => new { name = item.DisplayName, path = item.ExecutablePath, selected = item.IsSelected }),
                    hwid = vm.Hwid,
                    version = vm.VersionText,
                    runtime = vm.RuntimeStatus,
                    diagnostics = vm.DiagnosticsSummary,
                    configRefresh = vm.LastRefreshText,
                    accountRefresh = vm.LastAccountRefreshText,
                    update = vm.IsUpdateAvailable,
                    updatePrompt = vm.UpdatePrompt,
                    updateNotice = vm.UpdateNotice,
                    canDownload = !string.IsNullOrEmpty(vm.UpdateDownloadUrl),
                    checking = vm.IsCheckingForUpdates,
                    latest = vm.LatestVersion,
                    notes = vm.ReleaseNotes,
                    session = vm.SessionHistorySummary
                }
            }
        };
        return JsonSerializer.Serialize(payload, Json);
    }

    private static string WebFlag(string asset)
    {
        var file = Path.GetFileName(asset);
        return file.Equals("BrandMarkCompact.png", StringComparison.OrdinalIgnoreCase)
            ? ""
            : "/flags/" + file;
    }
}
