using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using ParadiseVPN.Core.Configuration;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Networking;
using ParadiseVPN.Core.Security;
using ParadiseVPN.Core.Services;
using ParadiseVPN.Core.Vpn;
using ParadiseVPN.App.Services;
using Windows.ApplicationModel;

namespace ParadiseVPN.App.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IAsyncDisposable
{
    private const string StartupTaskId = "ParadiseVPNStartup";
    private readonly TokenVault _vault = new();
    private readonly HwidProvider _hwidProvider = new();
    private readonly CabinetApiClient _cabinet;
    private readonly SessionService _session;
    private readonly SubscriptionClient _subscriptionClient;
    private readonly XrayConfigBuilder _configBuilder = new();
    private readonly TunnelBroker _tunnel = new();
    private readonly LocalProxyHost _proxy = new();
    private readonly RealtimeTelemetryService _telemetry = new();
    private readonly LocationQualityService _locationQuality = new();
    private readonly SessionHistoryService _sessionHistory = new();
    private readonly Dictionary<string, LocationQualitySnapshot> _locationQualityById = new(StringComparer.Ordinal);
    private readonly string _selectionPath = Path.Combine(AppOptions.DataDirectory, "selected-location.txt");
    private readonly string _onboardingPath = Path.Combine(AppOptions.DataDirectory, "onboarding-v1.complete");
    private IReadOnlyList<SubscriptionNode> _subscriptionNodes = [];
    private IReadOnlyList<ServerInfo> _cabinetServers = [];
    private CancellationTokenSource? _connectionCts;
    private bool _checkingTransport;
    private DateTimeOffset _lastTransportCheck;
    private DateTimeOffset _healthGraceUntil;
    private DateTimeOffset _healthWindowStart;
    private int _healthFailures;
    private int _healthRestarts;
    private bool _healthRestarting;
    private bool _usesProviderBalancing;
    private string? _subscriptionUrl;
    private string? _rawXrayJson;
    private long? _subscriptionId;
    private SubscriptionInfo? _subscription;
    private readonly AppUpdateService _updateService = new();
    private bool _isUpdateAvailable;
    private bool _isCheckingForUpdates;
    private int _updatePrompt;
    private string _updateNotice = "";
    private string _latestVersion = "";
    private string _releaseNotes = "";
    private string _updateDownloadUrl = "";
    private string _updateHtmlUrl = "";
    private string _giftCurrentTab = "buy";
    private string _giftTariffName = "Базовый тарифный план";
    private string _giftPromoGroupName = "Paradise Friends Promo";
    private int _selectedGiftPeriodDays = 14;
    private string _giftPaymentSource = "balance";
    private int _addDeviceCount = 1;
    private int _reduceDeviceTargetLimit = 1;
    private int _minDeviceLimit = 5;
    private decimal _devicePricePerMonthRubles;
    private decimal _calculatedAddCostRubles;
    private long _pricedPerDeviceKopeks;
    private int _pricedDays;
    private int _devicePriceGeneration;
    private bool _devicePriceLoading;
    private int _maxAdditionalDeviceCount = 20;
    private bool _devicePurchaseAvailable = true;
    private string _preferredLocationId = "auto";
    private bool _isAuthenticated;
    private bool _isInitializing = true;
    private long? _previousBalanceKopeks;
    private bool _onboardingComplete;
    private bool _isBusy;
    private string _errorMessage = "";
    private string _successMessage = "";
    private string _userName = "Paradise VPN";
    private string _userEmail = "";
    private string _balanceText = "0 ₽";
    private string _subscriptionStatus = L("Нет активной подписки", "No active subscription");
    private string _subscriptionTime = L("Оформите подписку в личном кабинете", "Choose a subscription in your account");
    private string _tariffName = "Paradise VPN";
    private string _deviceUsage = L("0 из 0 устройств", "0 of 0 devices");
    private string _trafficText = L("Безлимитный трафик", "Unlimited traffic");
    private double _trafficPercent;
    private string _lastRefreshText = L("Конфигурация ещё не обновлялась", "Configuration has not been updated yet");
    private string _lastAccountRefreshText = L("Данные кабинета ещё не обновлялись", "Account data has not been refreshed yet");
    private string _liveDownloadText = "↓ —";
    private string _liveUploadText = "↑ —";
    private string _connectionDurationText = "00:00:00";
    private string _sessionTrafficText = L("За сессию: —", "Session: —");
    private string _telemetryStatusText = L("Подключитесь, чтобы увидеть живые показатели", "Connect to view live metrics");
    private bool _autopayEnabled;
    private bool _isSubscriptionActive;
    private string _referralSummary = L("Приглашайте друзей и получайте бонусы", "Invite friends and earn bonuses");
    private string _referralLink = "";
    private string _giftSummary = L("Подарочные коды Paradise", "Paradise gift codes");
    private string _ticketSummary = L("Поддержка Paradise VPN", "Paradise VPN support");
    private VpnLocation? _selectedLocation;
    private VpnConnectionState _connectionState = VpnConnectionState.Disconnected;
    private bool _autoStart;
    private bool _refreshOnLaunch;
    private bool _autoCheckUpdates;
    private int _refreshIntervalHours;
    private PaymentMethodInfo? _selectedPaymentMethod;
    private LegalConsent _legalConsent = new();
    private TrialInfo? _trialInfo;
    private string _subscriptionLink = "";
    private string _referralCode = "";
    private string _referralMetrics = L("Нет приглашённых пользователей", "No invited users");
    private string _autoRouteExplanation = L("Auto подберёт лучший доступный маршрут", "Auto will select the best available route");
    private readonly HashSet<string> _pinnedLocationIds = new(StringComparer.OrdinalIgnoreCase);
    private string _locationQualityStatus = L("Нажмите кнопку пинга для проверки задержки", "Click the ping button to test latency");
    private DnsProfile _dnsProfile;
    private string _splitTunnelProcesses = "";
    private string _diagnosticsSummary = L("Диагностика ещё не выполнялась", "Diagnostics have not been run yet");
    private string _sessionHistorySummary = L("За неделю: нет завершённых сессий", "This week: no completed sessions");
    private string _paymentStatusText = L("Нет ожидающих платежей", "No pending payments");
    private ApplicationRoutingMode _applicationRoutingMode;
    private bool _isApplicationRoutingEnabled;
    private bool _domainRoutingEnabled;
    private bool _blockAdsAndTrackers;
    private FragmentationOptions _fragmentation = FragmentationOptions.Default;
    private bool _domainRoutingWhitelist;
    private readonly List<string> _domainRules = [];
    private string _applicationSearchText = "";
    private DateTimeOffset? _sessionStartedAt;
    private long _lastSessionDownloadedBytes;
    private long _lastSessionUploadedBytes;
    private VpnConnectionMode _vpnConnectionMode;

    public MainViewModel()
    {
        _cabinet = new CabinetApiClient(_vault);
        _session = new SessionService(_cabinet);
        _subscriptionClient = new SubscriptionClient(_hwidProvider);
        _autoStart = ReadAutoStart();
        _refreshOnLaunch = ReadRegistryInt("RefreshOnLaunch", 1) != 0;
        _autoCheckUpdates = ReadRegistryInt("AutoCheckUpdates", 1) != 0;
        _refreshIntervalHours = ReadRegistryInt("RefreshIntervalHours", 15) is var refreshInterval && refreshInterval is 0 or 5 or 15 or 60 ? refreshInterval : 15;
        _preferredLocationId = ReadPreferredLocation();
        _onboardingComplete = File.Exists(_onboardingPath);
        LoadPinnedLocations();
        _dnsProfile = (DnsProfile)ReadRegistryInt("DnsProfile", (int)DnsProfile.Automatic);
        if (!Enum.IsDefined(_dnsProfile))
            _dnsProfile = DnsProfile.Automatic;
        _splitTunnelProcesses = ReadRegistryString("SplitTunnelProcesses", "");
        _isApplicationRoutingEnabled = ReadRegistryInt("ApplicationRoutingEnabled", string.IsNullOrWhiteSpace(_splitTunnelProcesses) ? 0 : 1) != 0;
        _applicationRoutingMode = (ApplicationRoutingMode)ReadRegistryInt("ApplicationRoutingMode", (int)ApplicationRoutingMode.DirectBlockList);
        if (!Enum.IsDefined(_applicationRoutingMode))
            _applicationRoutingMode = ApplicationRoutingMode.DirectBlockList;
        _domainRoutingEnabled = ReadRegistryInt("DomainRoutingEnabled", 0) != 0;
        _blockAdsAndTrackers = ReadRegistryInt("BlockAdsAndTrackers", 0) != 0;
        _fragmentation = FragmentationOptions.Restore(ReadRegistryString("Fragmentation", ""));
        _domainRoutingWhitelist = ReadRegistryInt("DomainRoutingWhitelist", 0) != 0;
        foreach (var domain in ReadRegistryString("DomainRoutingDomains", "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cleaned = NormalizeDomain(domain);
            if (cleaned.Contains('.') && !_domainRules.Contains(cleaned))
                _domainRules.Add(cleaned);
        }
        _vpnConnectionMode = (VpnConnectionMode)ReadRegistryInt("VpnConnectionMode", (int)VpnConnectionMode.Tun);
        if (!Enum.IsDefined(_vpnConnectionMode))
            _vpnConnectionMode = VpnConnectionMode.Tun;
        SystemProxySettings.Restore();
        RefreshRunningApplications();
        RefreshSessionHistorySummary();
    }

    public ObservableCollection<VpnLocation> Locations { get; } = [];
    public ObservableCollection<DeviceInfo> Devices { get; } = [];
    public ObservableCollection<RenewalOption> RenewalOptions { get; } = [];
    public ObservableCollection<PaymentMethodInfo> PaymentMethods { get; } = [];
    public ObservableCollection<TicketInfo> Tickets { get; } = [];
    public ObservableCollection<RunningApplicationItem> RunningApplications { get; } = [];
    public ObservableCollection<RunningApplicationItem> FilteredRunningApplications { get; } = [];
    public ObservableCollection<UserGiftItem> MyGifts { get; } = [];
    public ObservableCollection<GiftPeriodOption> GiftPeriodOptions { get; } = [];

    public string ApplicationSearchText
    {
        get => _applicationSearchText;
        set
        {
            if (!Set(ref _applicationSearchText, value))
                return;

            ApplyApplicationSearch();
        }
    }

    private void ApplyApplicationSearch()
    {
        var query = ApplicationSearchText.Trim();

        var filtered = string.IsNullOrWhiteSpace(query)
            ? RunningApplications
            : RunningApplications.Where(item =>
                item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.ProcessName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                item.ExecutablePath.Contains(query, StringComparison.OrdinalIgnoreCase));

        ReplaceCollection(FilteredRunningApplications, filtered);
    }

    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        private set
        {
            if (!Set(ref _isAuthenticated, value))
                return;
            OnPropertyChanged(nameof(ShowLogin));
            OnPropertyChanged(nameof(ShowShell));
        }
    }
    public bool IsInitializing
    {
        get => _isInitializing;
        private set
        {
            if (Set(ref _isInitializing, value))
            {
                OnPropertyChanged(nameof(ShowSplash));
                OnPropertyChanged(nameof(ShowOnboarding));
                OnPropertyChanged(nameof(ShowLogin));
                OnPropertyChanged(nameof(ShowShell));
            }
        }
    }
    public bool ShowSplash => IsInitializing;
    public bool ShowOnboarding => !IsInitializing && !_onboardingComplete;
    public bool ShowLogin => !IsInitializing && _onboardingComplete && !IsAuthenticated;
    public bool ShowShell => !IsInitializing && _onboardingComplete && IsAuthenticated;
    public bool IsBusy { get => _isBusy; private set => Set(ref _isBusy, value); }
    public string ErrorMessage { get => _errorMessage; private set => Set(ref _errorMessage, value); }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string SuccessMessage { get => _successMessage; private set => Set(ref _successMessage, value); }
    public bool HasSuccess => !string.IsNullOrWhiteSpace(SuccessMessage);
    public string UserName { get => _userName; private set => Set(ref _userName, value); }
    public string UserEmail { get => _userEmail; private set => Set(ref _userEmail, value); }
    public string BalanceText { get => _balanceText; private set => Set(ref _balanceText, value); }
    public long BalanceKopeks => _previousBalanceKopeks ?? 0;
    public string SubscriptionStatus { get => _subscriptionStatus; private set => Set(ref _subscriptionStatus, value); }
    public string SubscriptionTime { get => _subscriptionTime; private set => Set(ref _subscriptionTime, value); }
    public string TariffName { get => _tariffName; private set => Set(ref _tariffName, value); }
    public string DeviceUsage { get => _deviceUsage; private set => Set(ref _deviceUsage, value); }
    public string TrafficText { get => _trafficText; private set => Set(ref _trafficText, value); }
    public double TrafficPercent { get => _trafficPercent; private set => Set(ref _trafficPercent, value); }
    public string LastRefreshText { get => _lastRefreshText; private set => Set(ref _lastRefreshText, value); }
    public string LastAccountRefreshText { get => _lastAccountRefreshText; private set => Set(ref _lastAccountRefreshText, value); }
    public string LiveDownloadText { get => _liveDownloadText; private set => Set(ref _liveDownloadText, value); }
    public string LiveUploadText { get => _liveUploadText; private set => Set(ref _liveUploadText, value); }
    public string ConnectionDurationText { get => _connectionDurationText; private set => Set(ref _connectionDurationText, value); }
    public string SessionTrafficText { get => _sessionTrafficText; private set => Set(ref _sessionTrafficText, value); }
    public string TelemetryStatusText { get => _telemetryStatusText; private set => Set(ref _telemetryStatusText, value); }
    public bool AutopayEnabled { get => _autopayEnabled; private set => Set(ref _autopayEnabled, value); }
    public string ReferralSummary { get => _referralSummary; private set => Set(ref _referralSummary, value); }
    public string ReferralLink { get => _referralLink; private set => Set(ref _referralLink, value); }
    public bool HasReferralLink => !string.IsNullOrWhiteSpace(ReferralLink);
    public string GiftSummary { get => _giftSummary; private set => Set(ref _giftSummary, value); }
    public string TicketSummary { get => _ticketSummary; private set => Set(ref _ticketSummary, value); }
    public string SubscriptionLink { get => _subscriptionLink; private set { Set(ref _subscriptionLink, value); OnPropertyChanged(nameof(HasSubscriptionLink)); } }
    public bool HasSubscriptionLink => !string.IsNullOrWhiteSpace(SubscriptionLink);
    public string ReferralCode { get => _referralCode; private set => Set(ref _referralCode, value); }
    public string ReferralMetrics { get => _referralMetrics; private set => Set(ref _referralMetrics, value); }
    public string AutoRouteExplanation { get => _autoRouteExplanation; private set => Set(ref _autoRouteExplanation, value); }
    public string LocationQualityStatus { get => _locationQualityStatus; private set => Set(ref _locationQualityStatus, value); }
    public DnsProfile DnsProfile
    {
        get => _dnsProfile;
        set
        {
            if (Set(ref _dnsProfile, value))
                WriteRegistryInt("DnsProfile", (int)value);
        }
    }
    public string SplitTunnelProcesses
    {
        get => _splitTunnelProcesses;
        private set
        {
            if (Set(ref _splitTunnelProcesses, value ?? ""))
                WriteRegistryString("SplitTunnelProcesses", value ?? "");
        }
    }

    public bool IsApplicationRoutingEnabled
    {
        get => _isApplicationRoutingEnabled;
        set
        {
            if (!Set(ref _isApplicationRoutingEnabled, value))
                return;
            WriteRegistryInt("ApplicationRoutingEnabled", value ? 1 : 0);
            OnPropertyChanged(nameof(ApplicationRoutingModeLabel));
            OnPropertyChanged(nameof(ApplicationRoutingSummary));
        }
    }

    public FragmentationOptions Fragmentation
    {
        get => _fragmentation;
        set
        {
            if (Set(ref _fragmentation, value))
                WriteRegistryString("Fragmentation", value.Store());
        }
    }

    public bool BlockAdsAndTrackers
    {
        get => _blockAdsAndTrackers;
        set
        {
            if (Set(ref _blockAdsAndTrackers, value))
                WriteRegistryInt("BlockAdsAndTrackers", value ? 1 : 0);
        }
    }

    public bool IsDomainRoutingEnabled
    {
        get => _domainRoutingEnabled;
        set
        {
            if (!Set(ref _domainRoutingEnabled, value))
                return;
            WriteRegistryInt("DomainRoutingEnabled", value ? 1 : 0);
            OnPropertyChanged(nameof(DomainRoutingSummary));
        }
    }

    public bool IsDomainWhitelist
    {
        get => _domainRoutingWhitelist;
        set
        {
            if (!Set(ref _domainRoutingWhitelist, value))
                return;
            WriteRegistryInt("DomainRoutingWhitelist", value ? 1 : 0);
            OnPropertyChanged(nameof(DomainRoutingSummary));
        }
    }

    public IReadOnlyList<string> DomainRules => _domainRules;

    public string DomainRoutingSummary
    {
        get
        {
            if (!IsDomainRoutingEnabled)
                return L("Все сайты", "All websites");
            var count = _domainRules.Count;
            var noun = RuDomainNoun(count);
            return IsDomainWhitelist
                ? L($"Только {count} {noun} через VPN", $"{count} domains through VPN")
                : L($"{count} {noun} {RuExcluded(count)} из VPN", $"{count} domains excluded");
        }
    }

    public void AddDomain(string raw)
    {
        var cleaned = NormalizeDomain(raw);
        if (!cleaned.Contains('.'))
            throw new InvalidOperationException(L("Введите домен вида: google.com", "Enter a domain like: google.com"));
        if (_domainRules.Contains(cleaned))
            throw new InvalidOperationException(L("Такой домен уже добавлен", "This domain is already added"));
        _domainRules.Add(cleaned);
        SaveDomainRules();
        OnPropertyChanged(nameof(DomainRules));
        OnPropertyChanged(nameof(DomainRoutingSummary));
    }

    public void RemoveDomain(string raw)
    {
        var cleaned = NormalizeDomain(raw);
        if (!_domainRules.Remove(cleaned))
            return;
        SaveDomainRules();
        OnPropertyChanged(nameof(DomainRules));
        OnPropertyChanged(nameof(DomainRoutingSummary));
    }

    public VpnConnectionMode VpnConnectionMode
    {
        get => _vpnConnectionMode;
        set
        {
            if (!Set(ref _vpnConnectionMode, value))
                return;
            WriteRegistryInt("VpnConnectionMode", (int)value);
            OnPropertyChanged(nameof(IsTunMode));
            OnPropertyChanged(nameof(IsProxyMode));
            OnPropertyChanged(nameof(VpnModeLabel));
            OnPropertyChanged(nameof(ProxyAddress));
        }
    }
    public bool IsTunMode => _vpnConnectionMode == VpnConnectionMode.Tun;
    public bool IsProxyMode => _vpnConnectionMode == VpnConnectionMode.Proxy;
    public string VpnModeLabel => _vpnConnectionMode == VpnConnectionMode.Tun
        ? L("TUN — системный туннель", "TUN — system tunnel")
        : L("Системный прокси — 127.0.0.1:10809", "System proxy — 127.0.0.1:10809");
    public string ProxyAddress => LocalProxyHost.Endpoint;

    public void SetVpnConnectionMode(VpnConnectionMode mode) => VpnConnectionMode = mode;

    public ApplicationRoutingMode ApplicationRoutingMode
    {
        get => _applicationRoutingMode;
        set
        {
            if (!Set(ref _applicationRoutingMode, value))
                return;
            WriteRegistryInt("ApplicationRoutingMode", (int)value);
            OnPropertyChanged(nameof(ApplicationRoutingModeLabel));
            OnPropertyChanged(nameof(ApplicationRoutingSummary));
        }
    }

    public string ApplicationRoutingModeLabel
    {
        get
        {
            if (!IsApplicationRoutingEnabled)
                return L("Выключена — весь трафик направляется через VPN", "Disabled — all traffic is routed through VPN");
            return ApplicationRoutingMode == ParadiseVPN.Core.Models.ApplicationRoutingMode.VpnAllowList
                ? L("Белый список · выбранные приложения через VPN", "Allow list · selected apps through VPN")
                : L("Чёрный список · выбранные приложения без VPN", "Block list · selected apps bypass VPN");
        }
    }

    public string ApplicationRoutingSummary
    {
        get
        {
            if (!IsApplicationRoutingEnabled)
                return L("Выключено · весь трафик через VPN", "Disabled · all traffic via VPN");
            var count = RunningApplications.Count(app => app.IsSelected);
            return count == 0
                ? L("Ни одно приложение не выбрано", "No applications selected")
                : L($"Выбрано: {count} · изменения применятся при следующем подключении", $"Selected: {count} · changes apply on the next connection");
        }
    }
    public string DiagnosticsSummary { get => _diagnosticsSummary; private set => Set(ref _diagnosticsSummary, value); }
    public string SessionHistorySummary { get => _sessionHistorySummary; private set => Set(ref _sessionHistorySummary, value); }
    public IReadOnlyList<SessionHistoryEntry> SessionHistoryEntries => _sessionHistory.Load();
    public string PaymentStatusText { get => _paymentStatusText; private set => Set(ref _paymentStatusText, value); }
    public bool LegalConsentRequired => _legalConsent.Required;
    public bool LegalConsentPrechecked => _legalConsent.Prechecked;
    public bool TrialAvailable => _trialInfo?.IsAvailable == true;
    public string TrialSummary => _trialInfo is { IsAvailable: true } trial
        ? $"{trial.DurationDays} {L("дней", "days")} · {(trial.RequiresPayment ? $"{trial.PriceRubles:0.##} ₽" : L("бесплатно", "free"))} · {(trial.TrafficLimitGb > 0 ? $"{trial.TrafficLimitGb:0.##} {L("ГБ", "GB")}" : L("безлимитный трафик", "unlimited traffic"))}"
        : _trialInfo?.ReasonUnavailable ?? L("Пробный период сейчас недоступен", "The trial is currently unavailable");
    public PaymentMethodInfo? SelectedPaymentMethod { get => _selectedPaymentMethod; set => Set(ref _selectedPaymentMethod, value); }
    public string Hwid => _hwidProvider.GetOrCreate();
    public string VersionText => $"Windows · {AppOptions.Version}";
    public int LocationCount => Math.Max(0, Locations.Count - 1);
    public string LocationCountText => LocationCount > 0
        ? L($"{LocationCount} доступно", $"{LocationCount} available")
        : L("Загружаем из подписки", "Loading from subscription");

    public string TermsUrl => "https://paradisevpn.su/terms";
    public string PrivacyUrl => "https://paradisevpn.su/privacy";
    public string GitHubReleasesUrl => AppUpdateService.ReleasesPageUrl;

    public bool IsUpdateAvailable { get => _isUpdateAvailable; private set => Set(ref _isUpdateAvailable, value); }
    public string UpdateNotice { get => _updateNotice; private set => Set(ref _updateNotice, value); }
    public int UpdatePrompt { get => _updatePrompt; private set => Set(ref _updatePrompt, value); }
    public bool IsCheckingForUpdates { get => _isCheckingForUpdates; private set => Set(ref _isCheckingForUpdates, value); }
    public string LatestVersion { get => _latestVersion; private set => Set(ref _latestVersion, value); }
    public string ReleaseNotes { get => _releaseNotes; private set => Set(ref _releaseNotes, value); }
    public string UpdateDownloadUrl { get => _updateDownloadUrl; private set => Set(ref _updateDownloadUrl, value); }
    public string UpdateHtmlUrl { get => _updateHtmlUrl; private set => Set(ref _updateHtmlUrl, value); }

    public string GiftCurrentTab
    {
        get => _giftCurrentTab;
        set
        {
            if (Set(ref _giftCurrentTab, value))
            {
                OnPropertyChanged(nameof(IsGiftBuyTab));
                OnPropertyChanged(nameof(IsGiftActivateTab));
                OnPropertyChanged(nameof(IsGiftMyGiftsTab));
                if (value == "my_gifts")
                    _ = LoadMyGiftsAsync();
            }
        }
    }
    public bool IsGiftBuyTab => GiftCurrentTab == "buy";
    public bool IsGiftActivateTab => GiftCurrentTab == "activate";
    public bool IsGiftMyGiftsTab => GiftCurrentTab == "my_gifts";

    public string GiftTariffName { get => _giftTariffName; private set => Set(ref _giftTariffName, value); }
    public string GiftPromoGroupName { get => _giftPromoGroupName; private set => Set(ref _giftPromoGroupName, value); }
    public string GiftPromoBannerText => L($"Ваша группа: {GiftPromoGroupName}", $"Your group: {GiftPromoGroupName}");
    public string GiftDiscountText => L("Персональные скидки применены к ценам", "Personal discounts applied to prices");

    public int SelectedGiftPeriodDays
    {
        get => _selectedGiftPeriodDays;
        set
        {
            if (Set(ref _selectedGiftPeriodDays, value))
            {
                OnPropertyChanged(nameof(SelectedGiftPriceRubles));
                OnPropertyChanged(nameof(SelectedGiftPriceFormatted));
                OnPropertyChanged(nameof(GiftBuyButtonText));
            }
        }
    }

    public decimal SelectedGiftPriceRubles => SelectedGiftPeriodDays switch
    {
        14 => 99.00m,
        30 => 149.00m,
        60 => 259.00m,
        90 => 399.00m,
        180 => 749.00m,
        365 => 1399.00m,
        _ => 99.00m
    };

    public string SelectedGiftPriceFormatted => $"{SelectedGiftPriceRubles:N2} ₽";
    public string GiftBuyButtonText => L($"Подарить {SelectedGiftPriceFormatted}", $"Gift for {SelectedGiftPriceFormatted}");

    public string GiftPaymentSource
    {
        get => _giftPaymentSource;
        set
        {
            if (Set(ref _giftPaymentSource, value))
            {
                OnPropertyChanged(nameof(IsGiftPayFromBalance));
                OnPropertyChanged(nameof(IsGiftPayFromGateway));
            }
        }
    }
    public string BalanceFromPayText => L($"С баланса ({BalanceText})", $"From balance ({BalanceText})");
    public bool IsGiftPayFromBalance => GiftPaymentSource == "balance";
    public bool IsGiftPayFromGateway => GiftPaymentSource == "gateway";

    public int AddDeviceCount
    {
        get => _addDeviceCount;
        set
        {
            if (Set(ref _addDeviceCount, Math.Clamp(value, 1, MaxAdditionalDeviceCount)))
            {
                if (_pricedPerDeviceKopeks > 0)
                    _calculatedAddCostRubles = _pricedPerDeviceKopeks * _addDeviceCount / 100m;
                OnPropertyChanged(nameof(CalculatedAddCostRubles));
                OnPropertyChanged(nameof(CalculatedAddCostFormatted));
                OnPropertyChanged(nameof(HasEnoughBalanceForDevices));
                OnPropertyChanged(nameof(DevicePricingSubtitle));
            }
        }
    }

    public int ReduceDeviceTargetLimit
    {
        get => _reduceDeviceTargetLimit;
        set => Set(ref _reduceDeviceTargetLimit, Math.Clamp(value, ReduceFloor, Math.Max(ReduceFloor, CurrentDeviceLimit - 1)));
    }

    public int CurrentDeviceLimit => _subscription?.DeviceLimit is > 0 ? _subscription.DeviceLimit : MinDeviceLimit;
    private string? _configurationBlockReason;
    public bool HasSubscription => _subscription is not null;
    public bool CanUseVpn => IsAuthenticated && _configurationBlockReason is null && VpnAccessPolicy.Allows(_subscription, Devices, Hwid, DateTimeOffset.UtcNow);
    public string VpnAccessReason => _configurationBlockReason ?? (_subscription is null
        ? L("Оформите подписку для подключения к VPN.", "Purchase a plan to connect to VPN.")
        : !_subscription.IsActive || _subscription.IsExpired || _subscription.EndDate <= DateTimeOffset.UtcNow
            ? L("Подписка истекла или неактивна. Продлите её.", "Your plan has expired or is inactive. Renew it.")
            : L("Достигнут лимит устройств. Отключите старое устройство или увеличьте лимит в разделе «Подписка».", "Device limit reached. Remove a device or add slots in Plan."));
    public IReadOnlyList<PurchaseTariff> PurchaseTariffs { get; private set; } = [];
    public Task LoadPurchaseOptionsAsync() => RunBusyAsync(async () =>
    {
        PurchaseTariffs = (await _session.GetPurchaseOptionsAsync()).Tariffs.Where(t => t.IsAvailable && t.Periods.Count > 0).ToArray();
        OnPropertyChanged(nameof(PurchaseTariffs));
    });
    public Task PurchaseTariffAsync(long tariffId, int days) => RunBusyAsync(async () =>
    {
        var period = PurchaseTariffs.FirstOrDefault(t => t.Id == tariffId)?.Periods.FirstOrDefault(p => p.Days == days);
        if (period is null) throw new InvalidOperationException(L("Выберите тариф и период.", "Choose a plan and period."));
        if (BalanceKopeks < period.PriceKopeks) throw new InvalidOperationException(L("Пополните баланс для покупки подписки.", "Add funds to purchase a plan."));
        var result = await _session.PurchaseTariffAsync(tariffId, days);
        await LoadAccountAsync();
        SetSuccess(result.Message ?? L("Подписка активирована.", "Plan activated."));
    });

    private void ClearVpnConfiguration()
    {
        _rawXrayJson = null;
        _subscriptionNodes = [];
        Locations.Clear();
        SelectedLocation = null;
        OnPropertyChanged(nameof(LocationCount));
        OnPropertyChanged(nameof(LocationCountText));
    }
    public int MinDeviceLimit => _minDeviceLimit;
    public int ConnectedDeviceCount => Devices.Count;
    public int ReduceFloor => Math.Max(1, Math.Max(_minDeviceLimit, ConnectedDeviceCount));
    public int RemainingSubscriptionDays
    {
        get
        {
            if (_subscription?.EndDate is { } expires)
            {
                var diff = (expires - DateTimeOffset.Now).TotalDays;
                return Math.Max(1, (int)Math.Ceiling(diff));
            }
            return 28;
        }
    }

    public decimal DevicePricePerMonthRubles => _devicePricePerMonthRubles;
    public int MaxAdditionalDeviceCount => Math.Max(1, _maxAdditionalDeviceCount);
    public bool DevicePurchaseAvailable => _devicePurchaseAvailable;
    public bool IsDevicePriceLoading => _devicePriceLoading;
    public bool HasEnoughBalanceForDevices => _calculatedAddCostRubles > 0 && BalanceKopeks >= (long)Math.Round(CalculatedAddCostRubles * 100m);
    public decimal CalculatedAddCostRubles => _calculatedAddCostRubles;
    public string CalculatedAddCostFormatted => _calculatedAddCostRubles > 0 ? $"{CalculatedAddCostRubles:0.##} ₽" : "";
    public string DevicePricingSubtitle => _pricedPerDeviceKopeks > 0 && _pricedDays > 0
        ? L($"{_pricedPerDeviceKopeks / 100m:0.##} ₽/устройство ({_pricedDays} дней)", $"{_pricedPerDeviceKopeks / 100m:0.##} ₽/device ({_pricedDays} days)")
        : "";
    public string AutopaySubtitle => L(
        $"За {Math.Max(1, _subscription?.AutopayDaysBefore ?? 3)} дн. до окончания",
        $"{Math.Max(1, _subscription?.AutopayDaysBefore ?? 3)} days before expiration");

    public bool RuntimeReady => RequiredRuntimeFiles.All(name =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, "Xray", name)));
    public string RuntimeStatus => RuntimeReady
        ? L("Xray Runtime готов к подключению", "Xray Runtime is ready")
        : L("Xray Runtime не установлен — выполните scripts\\Get-Xray.ps1", "Xray Runtime is not installed — run scripts\\Get-Xray.ps1");
    public string DiagnosticsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ParadiseVPN", "logs");

    public VpnLocation? SelectedLocation
    {
        get => _selectedLocation;
        set
        {
            if (!Set(ref _selectedLocation, value))
                return;
            if (value is not null)
            {
                _preferredLocationId = value.Id;
                SavePreferredLocation(value.Id);
            }
            OnPropertyChanged(nameof(SelectedLocationName));
            OnPropertyChanged(nameof(SelectedLocationSubtitle));
            OnPropertyChanged(nameof(SelectedLocationFlag));
            OnPropertyChanged(nameof(SelectedLocationFlagAsset));
            OnPropertyChanged(nameof(SelectedLocationProtocol));
        }
    }

    public string SelectedLocationName => SelectedLocation?.DisplayTitle ?? "Auto";
    public string SelectedLocationSubtitle => SelectedLocation is { IsAutomatic: false }
        ? L("Выбранная локация", "Selected location")
        : L("Обходит глушилки • Работает Gemini", "Bypasses jammers • Gemini works");
    public string SelectedLocationFlag => SelectedLocation?.Flag ?? "✦";
    public string SelectedLocationFlagAsset => SelectedLocation?.FlagAsset ?? "Assets/BrandMarkCompact.png";
    public string SelectedLocationProtocol => SelectedLocation?.Protocol ?? "VLESS";

    public VpnConnectionState ConnectionState
    {
        get => _connectionState;
        private set
        {
            if (!Set(ref _connectionState, value))
                return;
            if (value == VpnConnectionState.Connected)
                _telemetry.BeginSession();
            else
                _telemetry.EndSession();
            ApplyTelemetry(_telemetry.Sample(value));
            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(IsDisconnected));
            OnPropertyChanged(nameof(IsConnectionError));
            OnPropertyChanged(nameof(IsConnectionTransitioning));
            OnPropertyChanged(nameof(ConnectionTitle));
            OnPropertyChanged(nameof(ConnectionSubtitle));
            OnPropertyChanged(nameof(ConnectionBadge));
            OnPropertyChanged(nameof(ConnectionAction));
            OnPropertyChanged(nameof(PowerGlyph));
        }
    }

    public bool IsConnected => ConnectionState == VpnConnectionState.Connected;
    public bool IsDisconnected => ConnectionState == VpnConnectionState.Disconnected;
    public bool IsConnectionError => ConnectionState == VpnConnectionState.Error;
    public bool IsConnectionTransitioning => ConnectionState is VpnConnectionState.Connecting or VpnConnectionState.Disconnecting;
    public bool IsSubscriptionActive { get => _isSubscriptionActive; private set => Set(ref _isSubscriptionActive, value); }
    public string SubscriptionActiveLabel => L("АКТИВНА", "ACTIVE");
    public string ConnectionTitle => ConnectionState switch
    {
        VpnConnectionState.Connecting => L("Подключаем VPN…", "Connecting VPN…"),
        VpnConnectionState.Connected => L("VPN подключен", "VPN connected"),
        VpnConnectionState.Disconnecting => L("Отключаем…", "Disconnecting…"),
        VpnConnectionState.Error => L("Не удалось подключиться", "Could not connect"),
        _ => "Paradise VPN"
    };
    public string ConnectionSubtitle => ConnectionState switch
    {
        VpnConnectionState.Connected => L("Вы в Paradise", "You're in Paradise"),
        VpnConnectionState.Connecting => L("Проверяем сервер и запускаем защищённое соединение", "Checking the server and starting a secure connection"),
        VpnConnectionState.Disconnecting => L("Закрываем защищённый туннель", "Closing the protected tunnel"),
        VpnConnectionState.Error => string.IsNullOrWhiteSpace(ErrorMessage)
            ? L("Проверьте подключение и попробуйте ещё раз", "Check your connection and try again")
            : ErrorMessage,
        _ => L("Твой райский уголок интернета", "Your corner of paradise on the internet")
    };
    public string ConnectionBadge => ConnectionState switch
    {
        VpnConnectionState.Connected => L("Подключено", "Connected"),
        VpnConnectionState.Connecting => L("Подключение", "Connecting"),
        VpnConnectionState.Disconnecting => L("Отключение", "Disconnecting"),
        VpnConnectionState.Error => L("Ошибка", "Error"),
        _ => L("Отключено", "Disconnected")
    };
    public string ConnectionAction => ConnectionState switch
    {
        VpnConnectionState.Connected => L("Отключить", "Disconnect"),
        VpnConnectionState.Connecting => L("Отменить", "Cancel"),
        VpnConnectionState.Disconnecting => L("Отключаем…", "Disconnecting…"),
        VpnConnectionState.Error => L("Повторить", "Retry"),
        _ => L("Подключить", "Connect")
    };
    public string PowerGlyph => "\uE7E8";

    public bool AutoStart
    {
        get => _autoStart;
        set
        {
            if (Set(ref _autoStart, value))
                _ = WriteAutoStartAsync(value);
        }
    }

    public bool RefreshOnLaunch
    {
        get => _refreshOnLaunch;
        set
        {
            if (Set(ref _refreshOnLaunch, value))
                WriteRegistryInt("RefreshOnLaunch", value ? 1 : 0);
        }
    }

    public bool AutoCheckUpdates
    {
        get => _autoCheckUpdates;
        set
        {
            if (Set(ref _autoCheckUpdates, value))
                WriteRegistryInt("AutoCheckUpdates", value ? 1 : 0);
        }
    }

    public int RefreshIntervalHours
    {
        get => _refreshIntervalHours;
        set
        {
            var normalized = value is 0 or 5 or 15 or 60 ? value : 15;
            if (Set(ref _refreshIntervalHours, normalized))
                WriteRegistryInt("RefreshIntervalHours", normalized);
        }
    }

    public async Task InitializeAsync()
    {
        try
        {
            InitializeGiftPeriodOptions();
            OnPropertyChanged(nameof(RuntimeReady));
            OnPropertyChanged(nameof(RuntimeStatus));
            if (AutoCheckUpdates)
                _ = CheckForUpdatesAsync(silent: true);
            await RefreshAutoStartAsync();
            await LoadLegalConsentAsync();
            if (!_session.HasStoredSession)
                return;
            await RunBusyAsync(async () =>
            {
                IsAuthenticated = true;
                await LoadAccountAsync(refreshConfiguration: RefreshOnLaunch);
            }, logoutOnUnauthorized: true);
        }
        finally
        {
            IsInitializing = false;
        }
    }

    public void CompleteOnboarding()
    {
        try
        {
            Directory.CreateDirectory(AppOptions.DataDirectory);
            File.WriteAllText(_onboardingPath, AppOptions.Version);
        }
        catch
        {
        }
        _onboardingComplete = true;
        OnPropertyChanged(nameof(ShowOnboarding));
        OnPropertyChanged(nameof(ShowLogin));
        OnPropertyChanged(nameof(ShowShell));
    }

    public async Task RequestPasswordResetAsync(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new InvalidOperationException(L("Введите e-mail.", "Enter your email."));

        IsBusy = true;
        ClearNotices();
        try
        {
            await _session.RequestPasswordResetAsync(email);
            SetSuccess(L(
                "Ссылка для сброса пароля отправлена. Откройте письмо и перейдите по ссылке.",
                "A reset link has been sent. Open the email and follow the link."));
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoginAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            SetError(L("Введите e-mail и пароль.", "Enter your email and password."));
            return;
        }

        await RunBusyAsync(async () =>
        {
            await _session.LoginAsync(email, password);
            IsAuthenticated = true;
            await LoadAccountAsync();
        });
    }

    public async Task<RegisterResponse?> RegisterAsync(
        string firstName,
        string email,
        string password,
        string confirmPassword,
        bool acceptedLegal)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            SetError(L("Введите e-mail и пароль.", "Enter your email and password."));
            return null;
        }
        if (password.Length < 8)
        {
            SetError(L("Пароль должен содержать минимум 8 символов.", "Password must contain at least 8 characters."));
            return null;
        }
        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            SetError(L("Пароли не совпадают.", "Passwords do not match."));
            return null;
        }
        if (_legalConsent.Required && !acceptedLegal)
        {
            SetError(L("Примите условия использования и политику конфиденциальности.", "Accept the terms of service and privacy policy."));
            return null;
        }

        RegisterResponse? response = null;
        await RunBusyAsync(async () =>
        {
            response = await _session.RegisterAsync(
                firstName, email, password, acceptedLegal ? _legalConsent.SafeDocuments : []);
            SetSuccess(response.RequiresVerification
                ? L($"Письмо для подтверждения отправлено на {response.Email.TakeIfNotBlank() ?? email.Trim()}.", $"A verification email was sent to {response.Email.TakeIfNotBlank() ?? email.Trim()}.")
                : response.Message.TakeIfNotBlank() ?? L("Аккаунт создан. Теперь войдите.", "Account created. You can now sign in."));
        });
        return response;
    }

    public async Task<TelegramDeepLink?> BeginTelegramLoginAsync()
    {
        TelegramDeepLink? deepLink = null;
        await RunBusyAsync(async () => deepLink = await _session.RequestTelegramLoginAsync());
        return deepLink;
    }

    public async Task CompleteTelegramLoginAsync(string token, CancellationToken cancellationToken)
    {
        await RunBusyAsync(async () =>
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var auth = await _session.PollTelegramLoginAsync(token, cancellationToken);
                if (auth is not null)
                {
                    IsAuthenticated = true;
                    await LoadAccountAsync(cancellationToken);
                    return;
                }
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        });
    }

    public async Task ToggleConnectionAsync()
    {
        switch (ConnectionState)
        {
            case VpnConnectionState.Connecting:
                _connectionCts?.Cancel();
                return;
            case VpnConnectionState.Disconnecting:
                return;
            case VpnConnectionState.Connected:
                await DisconnectAsync();
                return;
            default:
                if (!IsBusy) await RunBusyAsync(ConnectAsync);
                return;
        }
    }

    public void SelectLocationFromQuickAction(string locationId)
    {
        var location = Locations.FirstOrDefault(candidate => candidate.Id == locationId);
        if (location is null)
            return;
        SelectedLocation = location;
    }

    public async Task SelectLocationAsync(string locationId)
    {
        if (!CanUseVpn || IsConnectionTransitioning || IsBusy) return;
        var location = Locations.FirstOrDefault(candidate => candidate.Id == locationId);
        if (location is null || location.Id == SelectedLocation?.Id)
            return;

        var reconnect = ConnectionState == VpnConnectionState.Connected;
        SelectedLocation = location;
        if (!reconnect)
            return;

        CompleteSessionHistory();
        ConnectionState = VpnConnectionState.Connecting;
        _connectionCts?.Cancel();
        _connectionCts?.Dispose();
        _connectionCts = new CancellationTokenSource();
        var cancellationToken = _connectionCts.Token;

        try
        {
            await DisconnectTransportAsync();
            if (string.IsNullOrWhiteSpace(_rawXrayJson))
                throw new InvalidOperationException(L("Конфигурация VPN не загружена.", "VPN configuration is not loaded."));
            var config = _configBuilder.Build(
                _rawXrayJson,
                location,
                DnsProfile.Automatic,
                ApplicationRoutingMode,
                ParseSelectedApplications(),
                _subscriptionNodes,
                _vpnConnectionMode,
                IsDomainRoutingEnabled,
                IsDomainWhitelist,
                _domainRules,
                BlockAdsAndTrackers,
                Fragmentation);
            await ConnectTransportAsync(config, cancellationToken);
            _healthFailures = 0;
            _healthGraceUntil = DateTimeOffset.UtcNow.AddSeconds(15);
            _lastTransportCheck = DateTimeOffset.UtcNow;
            ConnectionState = VpnConnectionState.Connected;
            _sessionStartedAt = DateTimeOffset.UtcNow;
            _lastSessionDownloadedBytes = 0;
            _lastSessionUploadedBytes = 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ConnectionState = VpnConnectionState.Disconnected;
        }
        catch (Exception exception)
        {
            SetError(FriendlyError(exception));
            ConnectionState = VpnConnectionState.Error;
        }
    }

    public Task RefreshAsync() => RunBusyAsync(() => LoadAccountAsync(refreshConfiguration: true));

    public Task RefreshLocationQualityAsync() => RunBusyAsync(RefreshLocationQualityCoreAsync);

    public Task BackgroundRefreshAsync() => RunBusyAsync(
        () => LoadAccountAsync(refreshConfiguration: false), clearNotices: false);

    public void RefreshRunningApplications()
    {
        var selected = ParseSelectedApplications().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var discovered = new Dictionary<string, RunningApplicationItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var name = process.ProcessName.Trim();
                if (string.IsNullOrWhiteSpace(name) || discovered.ContainsKey(name))
                    continue;
                string? path = null;
                try { path = process.MainModule?.FileName; } catch { /* protected system processes may not expose a path */ }
                if (string.IsNullOrWhiteSpace(path)) continue;
                var item = new RunningApplicationItem(name, path, selected.Contains(path));
                item.PropertyChanged += RunningApplication_PropertyChanged;
                discovered.Add(name, item);
                _ = LoadApplicationIconAsync(item);
            }
            catch { /* an exited process can disappear during enumeration */ }
            finally { process.Dispose(); }
        }

        RunningApplications.Clear();
        foreach (var item in discovered.Values.OrderBy(item => item.DisplayName, StringComparer.CurrentCultureIgnoreCase))
            RunningApplications.Add(item);

        ApplyApplicationSearch();
        OnPropertyChanged(nameof(ApplicationRoutingSummary));
    }

    private static async Task LoadApplicationIconAsync(RunningApplicationItem item) =>
        item.IconSource = await ApplicationIconService.TryLoadAsync(item.ExecutablePath);

    private void RunningApplication_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(RunningApplicationItem.IsSelected))
            return;
        SplitTunnelProcesses = string.Join(Environment.NewLine, RunningApplications
            .Where(item => item.IsSelected)
            .Select(item => item.ExecutablePath)
            .Take(32));
        OnPropertyChanged(nameof(ApplicationRoutingSummary));
    }

    public Task RunDiagnosticsAsync() => RunBusyAsync(() =>
    {
        var runtime = RuntimeReady ? L("Runtime готов", "Runtime ready") : L("Runtime не установлен", "Runtime missing");
        var subscription = !string.IsNullOrWhiteSpace(_subscriptionUrl) ? L("подписка получена", "subscription available") : L("подписка недоступна", "subscription unavailable");
        DiagnosticsSummary = $"{runtime} · {subscription} · {LocationQualityStatus}";
        return Task.CompletedTask;
    });

    public void UpdateRealtimeTelemetry()
    {
        if (IsConnected && !CanUseVpn)
        {
            ClearVpnConfiguration();
            _ = DisconnectAsync();
            OnPropertyChanged(nameof(CanUseVpn));
            return;
        }
        if (IsConnected && !_checkingTransport && !_healthRestarting && DateTimeOffset.UtcNow - _lastTransportCheck > TimeSpan.FromSeconds(20))
            _ = CheckTransportAsync();
        var telemetry = _telemetry.Sample(ConnectionState);
        _lastSessionDownloadedBytes = telemetry.SessionDownloadedBytes;
        _lastSessionUploadedBytes = telemetry.SessionUploadedBytes;
        ApplyTelemetry(telemetry);
    }

    private async Task CheckTransportAsync()
    {
        _checkingTransport = true;
        _lastTransportCheck = DateTimeOffset.UtcNow;
        var generation = _connectionCts;
        try
        {
            if (DateTimeOffset.UtcNow < _healthGraceUntil) return;
            var running = IsProxyMode ? _proxy.IsRunning : await _tunnel.CheckRunningAsync();
            if (generation != _connectionCts || !IsConnected) return;
            var healthy = running && (_usesProviderBalancing || await ConnectivityProbe.CheckAsync(IsProxyMode, CancellationToken.None));
            if (generation != _connectionCts || !IsConnected) return;
            if (healthy)
            {
                _healthFailures = 0;
                return;
            }
            _healthFailures++;
            if (_healthFailures >= 2 && AllowHealthRestart())
            {
                _healthFailures = 0;
                _healthRestarting = true;
                try { await RecoverNetworkAsync(); }
                finally { _healthRestarting = false; }
                return;
            }
            if (!running && _healthRestarts >= 8)
            {
                CompleteSessionHistory();
                await DisconnectTransportAsync();
                ConnectionState = VpnConnectionState.Error;
                SetError(L("Процесс VPN остановлен. Подключитесь повторно.", "VPN process stopped. Connect again."));
            }
        }
        catch (Exception exception)
        {
            if (generation == _connectionCts)
            {
                ConnectionState = VpnConnectionState.Error;
                SetError(FriendlyError(exception));
            }
        }
        finally { _checkingTransport = false; }
    }

    private bool AllowHealthRestart()
    {
        var now = DateTimeOffset.UtcNow;
        if (now - _healthWindowStart > TimeSpan.FromMinutes(30))
        {
            _healthWindowStart = now;
            _healthRestarts = 0;
        }
        if (_healthRestarts >= 8) return false;
        _healthRestarts++;
        return true;
    }

    public async Task RecoverNetworkAsync()
    {
        if (!IsConnected || IsBusy || IsConnectionTransitioning) return;
        await RunBusyAsync(async () =>
        {
            await DisconnectAsync();
            await ConnectAsync();
        });
    }

    public async Task RenewAsync(RenewalOption option)
    {
        await RunBusyAsync(async () =>
        {
            var subscription = _subscription ?? throw new InvalidOperationException(
                L("Обновите данные подписки перед продлением.", "Refresh subscription details before renewing."));
            var result = await _session.RenewSubscriptionAsync(option.PeriodDays, subscription);
            SetSuccess(result.Message ?? L($"Подписка продлена на {option.PeriodDays} дней.", $"Subscription renewed for {option.PeriodDays} days."));
            await LoadAccountAsync();
        }, clearNotices: false);
    }

    public async Task SetAutopayAsync(bool enabled)
    {
        await RunBusyAsync(async () =>
        {
            var result = await _session.UpdateAutopayAsync(enabled, 3, _subscriptionId);
            AutopayEnabled = result.Enabled;
            SetSuccess(enabled
                ? L("Автопродление включено.", "Automatic renewal enabled.")
                : L("Автопродление выключено.", "Automatic renewal disabled."));
        }, clearNotices: false);
    }

    public async Task RenameDeviceAsync(DeviceInfo device, string? name)
    {
        await RunBusyAsync(async () =>
        {
            await _session.RenameDeviceAsync(device.Hwid, name, _subscriptionId);
            SetSuccess(L("Название устройства обновлено.", "Device name updated."));
            await RefreshDevicesAsync();
        }, clearNotices: false);
    }

    public async Task DeleteDeviceAsync(DeviceInfo device)
    {
        await RunBusyAsync(async () =>
        {
            var result = await _session.DeleteDeviceAsync(device.Hwid, _subscriptionId);
            SetSuccess(result.Message ?? L("Устройство отключено.", "Device disconnected."));
            if (device.Hwid == Hwid) await DisconnectAsync();
            await LoadAccountAsync(refreshConfiguration: device.Hwid != Hwid);
        }, clearNotices: false);
    }

    public async Task ActivatePromoAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            SetError(L("Введите промокод.", "Enter a promo code."));
            return;
        }
        await RunBusyAsync(async () =>
        {
            var result = await _session.ActivatePromoAsync(code, _subscriptionId);
            SetSuccess(result.Message ?? L("Промокод активирован.", "Promo code activated."));
            await LoadAccountAsync();
        }, clearNotices: false);
    }

    public async Task<Uri?> CreateTopUpAsync(decimal amountRubles, PaymentMethodInfo? method)
    {
        Uri? resultUri = null;
        if (method is null)
        {
            SetError(L("Выберите способ оплаты.", "Choose a payment method."));
            return null;
        }
        if (method.IsTelegramStars)
        {
            SetSuccess(L("Оплата Telegram Stars выполняется в Paradise VPN Bot.", "Telegram Stars payment is completed in Paradise VPN Bot."));
            return new Uri("https://t.me/paradise_vpn_bot");
        }
        if (amountRubles <= 0)
        {
            SetError(L("Укажите сумму пополнения.", "Enter a top-up amount."));
            return null;
        }
        var amountKopeks = checked((long)Math.Round(amountRubles * 100m));
        if (method.MinAmountKopeks > 0 && amountKopeks < method.MinAmountKopeks)
        {
            SetError(L($"Минимальная сумма для этого способа — {method.MinAmountKopeks / 100m:0.##} ₽.", $"The minimum amount for this method is {method.MinAmountKopeks / 100m:0.##} ₽."));
            return null;
        }
        if (method.MaxAmountKopeks > 0 && amountKopeks > method.MaxAmountKopeks)
        {
            SetError(L($"Максимальная сумма для этого способа — {method.MaxAmountKopeks / 100m:0.##} ₽.", $"The maximum amount for this method is {method.MaxAmountKopeks / 100m:0.##} ₽."));
            return null;
        }
        await RunBusyAsync(async () =>
        {
            var topUp = await _session.CreateTopUpAsync(amountKopeks, method.Id, method.SafeOptions.FirstOrDefault()?.Id);
            if (Uri.TryCreate(topUp.PaymentUrl, UriKind.Absolute, out var uri))
                resultUri = uri;
            else
                throw new InvalidOperationException(L("Кабинет не вернул ссылку на оплату.", "The account did not return a payment link."));
            PaymentStatusText = L("Ожидаем оплату · баланс будет проверяться при фоновой синхронизации", "Awaiting payment · the balance will be checked during background refresh");
            SetSuccess(L("Ссылка на оплату создана.", "Payment link created."));
        });
        return resultUri;
    }

    public async Task ActivateGiftAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            SetError(L("Введите подарочный код.", "Enter a gift code."));
            return;
        }
        await RunBusyAsync(async () =>
        {
            var result = await _session.ActivateGiftAsync(code);
            var details = result.TariffName is not null
                ? L($"Подарок активирован: {result.TariffName}{(result.PeriodDays is > 0 ? $", {result.PeriodDays} дн." : "")}.", $"Gift activated: {result.TariffName}{(result.PeriodDays is > 0 ? $", {result.PeriodDays} days" : "")}.")
                : result.Message ?? L("Подарок активирован.", "Gift activated.");
            SetSuccess(details);
            await LoadAccountAsync();
        }, clearNotices: false);
    }

    public async Task CreateTicketAsync(string title, string message)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message))
        {
            SetError(L("Заполните тему и сообщение.", "Enter a subject and message."));
            return;
        }
        await RunBusyAsync(async () =>
        {
            var ticket = await _session.CreateTicketAsync(title, message);
            Tickets.Insert(0, ticket);
            TicketSummary = L($"{Tickets.Count} обращений", $"{Tickets.Count} tickets");
            SetSuccess(L("Обращение создано. Поддержка ответит в кабинете.", "Ticket created. Support will reply in your account."));
        });
    }

    public async Task<TicketDetailInfo?> GetTicketAsync(long ticketId)
    {
        TicketDetailInfo? detail = null;
        await RunBusyAsync(async () => detail = await _session.GetTicketAsync(ticketId));
        return detail;
    }

    public async Task<bool> SendTicketMessageAsync(long ticketId, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            SetError(L("Введите сообщение для поддержки.", "Enter a message for support."));
            return false;
        }
        var sent = false;
        await RunBusyAsync(async () =>
        {
            await _session.AddTicketMessageAsync(ticketId, message);
            sent = true;
            SetSuccess(L("Сообщение отправлено в поддержку.", "Message sent to support."));
            await LoadAccountAsync(refreshConfiguration: false);
        });
        return sent;
    }

    public async Task ActivateTrialAsync()
    {
        await RunBusyAsync(async () =>
        {
            await _session.ActivateTrialAsync();
            SetSuccess(L("Пробный период активирован.", "Trial activated."));
            await LoadAccountAsync(refreshConfiguration: true);
        });
    }

    public void SetGiftTab(string tab) => GiftCurrentTab = tab;

    public void InitializeGiftPeriodOptions()
    {
        GiftPeriodOptions.Clear();
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 14, PeriodLabel = L("2 недели", "2 weeks"), PriceRubles = 99.00m });
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 30, PeriodLabel = L("1 месяц", "1 month"), PriceRubles = 149.00m });
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 60, PeriodLabel = L("2 месяца", "2 months"), PriceRubles = 259.00m });
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 90, PeriodLabel = L("3 месяца", "3 months"), PriceRubles = 399.00m });
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 180, PeriodLabel = L("6 месяцев", "6 months"), PriceRubles = 749.00m });
        GiftPeriodOptions.Add(new GiftPeriodOption { PeriodDays = 365, PeriodLabel = L("12 месяцев", "12 months"), PriceRubles = 1399.00m });
    }

    public async Task<string?> BuyGiftAsync()
    {
        string? paymentUrl = null;
        await RunBusyAsync(async () =>
        {
            var tariffId = _subscription?.TariffId ?? 1;
            var result = await _session.BuyGiftAsync(tariffId, SelectedGiftPeriodDays, "balance", null);
            if (!string.IsNullOrEmpty(result.PaymentUrl))
            {
                paymentUrl = result.PaymentUrl;
                SetSuccess(L("Ссылка на оплату создана. Открываем страницу оплаты...", "Payment link created. Opening payment page..."));
            }
            else if (!string.IsNullOrEmpty(result.EffectiveCode))
            {
                SetSuccess(L($"Подарочный код создан: {result.EffectiveCode}", $"Gift code created: {result.EffectiveCode}"));
                GiftCurrentTab = "my_gifts";
                await LoadMyGiftsAsync();
            }
            else
            {
                SetSuccess(result.Message ?? L("Подарок успешно оформлен!", "Gift created successfully!"));
                GiftCurrentTab = "my_gifts";
                await LoadMyGiftsAsync();
            }
            await LoadAccountAsync(refreshConfiguration: false);
        }, clearNotices: false);
        return paymentUrl;
    }

    public async Task LoadMyGiftsAsync()
    {
        try
        {
            var response = await _session.GetGiftsListAsync();
            MyGifts.Clear();
            if (response?.Items is not null)
            {
                foreach (var item in response.Items)
                    MyGifts.Add(item);
            }
        }
        catch
        {
        }
    }

    public void IncrementAddDevice() => AddDeviceCount++;
    public void DecrementAddDevice() => AddDeviceCount--;

    public void IncrementReduceDevice() => ReduceDeviceTargetLimit++;
    public void DecrementReduceDevice() => ReduceDeviceTargetLimit--;

    public void PrepareDeviceLimits()
    {
        AddDeviceCount = 1;
        if (_pricedPerDeviceKopeks > 0)
            _calculatedAddCostRubles = _pricedPerDeviceKopeks / 100m;
        _reduceDeviceTargetLimit = Math.Max(ReduceFloor, CurrentDeviceLimit - 1);
        OnPropertyChanged(nameof(CurrentDeviceLimit));
        OnPropertyChanged(nameof(MinDeviceLimit));
        OnPropertyChanged(nameof(ConnectedDeviceCount));
        OnPropertyChanged(nameof(RemainingSubscriptionDays));
        OnPropertyChanged(nameof(CalculatedAddCostRubles));
        OnPropertyChanged(nameof(CalculatedAddCostFormatted));
        OnPropertyChanged(nameof(DevicePricingSubtitle));
        OnPropertyChanged(nameof(ReduceDeviceTargetLimit));

        _ = RefreshDeviceLimitsAsync();
    }

    public async Task RefreshDeviceLimitsAsync()
    {
        var generation = ++_devicePriceGeneration;
        var count = Math.Max(1, AddDeviceCount);
        _devicePriceLoading = true;
        OnPropertyChanged(nameof(IsDevicePriceLoading));
        try
        {
            var priceInfo = await _session.GetDevicePriceAsync(count, _subscriptionId);
            if (generation != _devicePriceGeneration)
                return;
            if (priceInfo is null)
                throw new InvalidOperationException("Device price unavailable.");

            var totalKopeks = priceInfo.EffectiveTotalKopeks;
            var perDeviceKopeks = priceInfo.EffectivePerDeviceKopeks;
            if (perDeviceKopeks <= 0 && totalKopeks > 0)
                perDeviceKopeks = totalKopeks / count;
            if (totalKopeks <= 0 && perDeviceKopeks > 0)
                totalKopeks = perDeviceKopeks * count;
            if (perDeviceKopeks > 0)
                _devicePricePerMonthRubles = perDeviceKopeks / 100.0m;
            _pricedPerDeviceKopeks = perDeviceKopeks;
            _pricedDays = priceInfo.DaysLeft > 0 ? priceInfo.DaysLeft : RemainingSubscriptionDays;
            _calculatedAddCostRubles = totalKopeks / 100.0m;
            _maxAdditionalDeviceCount = priceInfo.CanAdd > 0 ? Math.Min(20, priceInfo.CanAdd) : 20;
            _devicePurchaseAvailable = priceInfo.Available;
            if (_addDeviceCount > MaxAdditionalDeviceCount)
            {
                _addDeviceCount = MaxAdditionalDeviceCount;
                _calculatedAddCostRubles = _pricedPerDeviceKopeks * _addDeviceCount / 100m;
                OnPropertyChanged(nameof(AddDeviceCount));
            }
            OnPropertyChanged(nameof(DevicePricePerMonthRubles));
            OnPropertyChanged(nameof(MaxAdditionalDeviceCount));
            OnPropertyChanged(nameof(DevicePurchaseAvailable));
            OnPropertyChanged(nameof(HasEnoughBalanceForDevices));
            OnPropertyChanged(nameof(CalculatedAddCostRubles));
            OnPropertyChanged(nameof(CalculatedAddCostFormatted));
            OnPropertyChanged(nameof(DevicePricingSubtitle));
            StartupDiagnostics.Write($"Device price x{count}: {_calculatedAddCostRubles:0.##} ₽, slot {_devicePricePerMonthRubles:0.##} ₽, {_pricedDays} days.");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("Device price was not loaded.", exception);
        }
        finally
        {
            if (generation == _devicePriceGeneration)
            {
                _devicePriceLoading = false;
                OnPropertyChanged(nameof(IsDevicePriceLoading));
            }
        }

        if (generation != _devicePriceGeneration)
            return;

        try
        {
            var redInfo = await _session.GetDeviceReductionInfoAsync(_subscriptionId);
            if (redInfo != null && redInfo.MinDeviceLimit > 0)
            {
                _minDeviceLimit = redInfo.MinDeviceLimit;
                OnPropertyChanged(nameof(MinDeviceLimit));
                _reduceDeviceTargetLimit = Math.Clamp(_reduceDeviceTargetLimit, ReduceFloor, Math.Max(ReduceFloor, CurrentDeviceLimit - 1));
                OnPropertyChanged(nameof(ReduceDeviceTargetLimit));
            }
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("Device reduction limits were not loaded.", exception);
        }
    }

    public async Task BuyAdditionalDevicesAsync()
    {
        if (!IsSubscriptionActive || !DevicePurchaseAvailable || !HasEnoughBalanceForDevices || IsDevicePriceLoading) return;
        await RunBusyAsync(async () =>
        {
            var added = AddDeviceCount;
            var newLimit = CurrentDeviceLimit + added;
            var result = await _session.PurchaseDevicesAsync(added, _subscriptionId);
            SetSuccess(result.Message ?? L("Устройства успешно добавлены к подписке.", "Devices added to subscription."));
            AccountAlerts.SlotsPurchased(added, newLimit);
            await LoadAccountAsync();
        }, clearNotices: false);
    }

    public async Task DecreaseDeviceLimitAsync()
    {
        if (_subscription is null || ReduceDeviceTargetLimit < ReduceFloor || ReduceDeviceTargetLimit >= CurrentDeviceLimit)
            return;
        await RunBusyAsync(async () =>
        {
            var result = await _session.ReduceDevicesAsync(ReduceDeviceTargetLimit, _subscriptionId);
            SetSuccess(result.Message ?? L("Лимит устройств уменьшен.", "Device limit decreased."));
            await LoadAccountAsync(refreshConfiguration: false);
        }, clearNotices: false);
    }

    public async Task RevokeSubscriptionAsync()
    {
        if (!HasSubscription)
            return;
        await RunBusyAsync(async () =>
        {
            await _session.RevokeSubscriptionAsync(_subscriptionId);
            SetSuccess(L("Подписка перевыпущена. Устройства отключены.", "Subscription reissued. Devices were disconnected."));
            await LoadAccountAsync(refreshConfiguration: true);
        }, clearNotices: false);
    }

    public void ShowUpdateDetails()
    {
        if (IsUpdateAvailable)
            UpdatePrompt++;
    }

    public async Task CheckForUpdatesAsync(bool silent = false)
    {
        if (IsCheckingForUpdates)
            return;

        if (!silent) UpdateNotice = "";
        IsCheckingForUpdates = true;
        try
        {
            var update = await _updateService.CheckForUpdateAsync(AppOptions.Version);
            var newRelease = !IsUpdateAvailable || LatestVersion != update.LatestVersion;
            LatestVersion = update.LatestVersion;
            ReleaseNotes = update.ReleaseNotes;
            UpdateDownloadUrl = update.DownloadUrl;
            UpdateHtmlUrl = update.HtmlUrl;
            IsUpdateAvailable = update.HasUpdate;

            if (update.HasUpdate && (!silent || (AutoCheckUpdates && newRelease)))
                ShowUpdateDetails();
            else if (!update.HasUpdate && !silent)
                UpdateNotice = L("У вас установлена актуальная версия.", "You have the latest version installed.");
        }
        catch (Exception ex)
        {
            if (!silent)
                UpdateNotice = L("Не удалось проверить обновления. Попробуйте позже.", "Could not check for updates. Try again later.");
            Debug.WriteLine(ex);
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    public void ClearNotices()
    {
        SetError("");
        SetSuccess("");
    }

    private int _accountGeneration;

    public async Task LogoutAsync()
    {
        _accountGeneration++;
        IsAuthenticated = false;
        CompleteSessionHistory();
        _connectionCts?.Cancel();
        var logout = _session.LogoutAsync();
        try { await DisconnectTransportAsync(); }
        finally
        {
            _rawXrayJson = null;
            _subscriptionUrl = null;
            _subscription = null;
            SubscriptionLink = "";
            _subscriptionNodes = [];
            Locations.Clear();
            Devices.Clear();
            RenewalOptions.Clear();
            PaymentMethods.Clear();
            Tickets.Clear();
            ConnectionState = VpnConnectionState.Disconnected;
            await logout;
        }
    }

    private async Task ConnectAsync()
    {
        try { await LoadAccountAsync(refreshConfiguration: false); }
        catch (Exception exception) { SetError(FriendlyError(exception)); return; }
        if (!CanUseVpn) { SetError(VpnAccessReason); return; }
        if (!Uri.TryCreate(_subscriptionUrl, UriKind.Absolute, out var subscriptionUri))
        {
            SetError(L("Нет доступной конфигурации. Обновите подписку.", "No configuration is available. Update your subscription."));
            ConnectionState = VpnConnectionState.Error;
            return;
        }

        ClearNotices();
        ConnectionState = VpnConnectionState.Connecting;
        _connectionCts?.Dispose();
        _connectionCts = new CancellationTokenSource();
        var cancellationToken = _connectionCts.Token;
        VpnLocation? selected = null;
        try
        {
            var requestedId = SelectedLocation?.Id ?? _preferredLocationId;
            await RefreshSubscriptionConfigurationAsync(subscriptionUri, cancellationToken);
            selected = Locations.FirstOrDefault(location => location.Id == requestedId);
            if (selected is null)
                throw new InvalidOperationException(L("Выбранная локация больше не найдена. Обновите список серверов.", "The selected location is no longer available. Update the server list."));
            SelectedLocation = selected;
            var config = _configBuilder.Build(
                _rawXrayJson!,
                selected,
                DnsProfile.Automatic,
                ApplicationRoutingMode,
                ParseSelectedApplications(),
                _subscriptionNodes,
                _vpnConnectionMode,
                IsDomainRoutingEnabled,
                IsDomainWhitelist,
                _domainRules,
                BlockAdsAndTrackers,
                Fragmentation);
            await ConnectTransportAsync(config, cancellationToken);
            _healthFailures = 0;
            _healthGraceUntil = DateTimeOffset.UtcNow.AddSeconds(15);
            _lastTransportCheck = DateTimeOffset.UtcNow;
            ConnectionState = VpnConnectionState.Connected;
            _sessionStartedAt = DateTimeOffset.UtcNow;
            _lastSessionDownloadedBytes = 0;
            _lastSessionUploadedBytes = 0;
            await RefreshDevicesAsync();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ConnectionState = VpnConnectionState.Disconnected;
        }
        catch (Exception exception)
        {
            await DisconnectTransportAsync();
            SetError(FriendlyError(exception));
            ConnectionState = VpnConnectionState.Error;
        }
    }

    private async Task ConnectTransportAsync(string config, CancellationToken cancellationToken)
    {
        try
        {
            var usesBalancer = XrayConfigBuilder.UsesBalancer(config);
            if (IsProxyMode) await _proxy.ConnectAsync(config, cancellationToken);
            else await _tunnel.ConnectAsync(config, cancellationToken);
            _usesProviderBalancing = usesBalancer;
            if (usesBalancer)
            {
                DiagnosticsSummary = L("Ядро запущено. Доступность выходов проверяет Xray.", "Core started. Xray checks outbound availability.");
                return;
            }
            var available = await ConnectivityProbe.CheckAsync(IsProxyMode, cancellationToken);
            DiagnosticsSummary = available
                ? L("HTTPS доступен. Маршрут определяется профилем; IP выхода отдельно не проверен.", "HTTPS is reachable. Profile routing applies; exit IP is not independently verified.")
                : L("Ядро запущено. Проверка HTTPS ещё не прошла.", "Core started. The HTTPS check has not passed yet.");
        }
        catch
        {
            await DisconnectTransportAsync();
            throw;
        }
    }

    private async Task DisconnectTransportAsync()
    {
        await _proxy.DisconnectAsync();
        await _tunnel.DisconnectAsync();
    }

    private async Task DisconnectAsync()
    {
        ClearNotices();
        CompleteSessionHistory();
        ConnectionState = VpnConnectionState.Disconnecting;
        try
        {
            await DisconnectTransportAsync();
            ConnectionState = VpnConnectionState.Disconnected;
        }
        catch (Exception exception)
        {
            SetError(FriendlyError(exception));
            ConnectionState = VpnConnectionState.Error;
        }
    }

    private async Task LoadAccountAsync(
        CancellationToken cancellationToken = default,
        bool refreshConfiguration = true)
    {
        var generation = _accountGeneration;
        var snapshot = await _session.LoadAsync(cancellationToken);
        if (generation != _accountGeneration) return;
        UserName = snapshot.User.DisplayName;
        UserEmail = snapshot.User.Email ?? snapshot.User.Username ?? "";

        _previousBalanceKopeks = snapshot.Balance.BalanceKopeks;
        AccountAlerts.Publish(snapshot, (message, error) =>
        {
            if (error) SetError(message);
            else SetSuccess(message);
        });

        BalanceText = $"{snapshot.Balance.BalanceRubles:0.##} ₽";
        OnPropertyChanged(nameof(BalanceKopeks));
        OnPropertyChanged(nameof(HasEnoughBalanceForDevices));
        _subscriptionUrl = snapshot.SubscriptionUrl;
        SubscriptionLink = snapshot.SubscriptionUrl ?? "";
        _subscriptionId = snapshot.Subscription?.Id;
        _subscription = snapshot.Subscription;
        _cabinetServers = snapshot.Subscription?.Servers ?? [];

        if (snapshot.Subscription is { } subscription)
        {
            IsSubscriptionActive = VpnAccessPolicy.HasActivePlan(subscription, DateTimeOffset.UtcNow);
            SubscriptionStatus = subscription.IsTrial
                ? L("Пробный период", "Trial")
                : subscription.IsActive ? L("Подписка активна", "Subscription active") : L("Подписка неактивна", "Subscription inactive");
            TariffName = subscription.TariffName.TakeIfNotBlank() ?? (subscription.IsTrial ? L("Пробный тариф", "Trial plan") : L("Безлимит", "Unlimited"));
            DeviceUsage = L($"{snapshot.Devices.Count} из {subscription.DeviceLimit} подключено", $"{snapshot.Devices.Count} of {subscription.DeviceLimit} connected");
            SubscriptionTime = FormatRemaining(subscription.TimeLeftDisplay, subscription.DaysLeft, subscription.HoursLeft, subscription.MinutesLeft);
            AutopayEnabled = subscription.AutopayEnabled;
            TrafficPercent = (double)Math.Clamp(subscription.TrafficPercent ?? 0, 0, 100);
            var trafficUsed = subscription.TrafficUsedGb ?? 0;
            var trafficLimit = subscription.TrafficLimitGb ?? 0;
            TrafficText = trafficLimit > 0
                ? L($"Использовано {trafficUsed:0.##} из {trafficLimit:0.##} ГБ", $"Used {trafficUsed:0.##} of {trafficLimit:0.##} GB")
                : L("Безлимитный трафик", "Unlimited traffic");
        }
        else
        {
            IsSubscriptionActive = false;
            SubscriptionStatus = L("Нет активной подписки", "No active subscription");
            SubscriptionTime = L("Оформите подписку в личном кабинете", "Choose a subscription in your account");
            TariffName = "Paradise VPN";
            DeviceUsage = L("0 устройств", "0 devices");
            AutopayEnabled = false;
            TrafficPercent = 0;
            TrafficText = L("Подписка не активна", "Subscription inactive");
        }

        ReplaceCollection(Devices, snapshot.Devices);
        ClampReduceTarget();
        _configurationBlockReason = null;
        OnPropertyChanged(nameof(CanUseVpn));
        OnPropertyChanged(nameof(VpnAccessReason));
        if (!CanUseVpn)
        {
            ClearVpnConfiguration();
            if (IsConnected || IsConnectionTransitioning) await DisconnectAsync();
        }
        ReplaceCollection(RenewalOptions, snapshot.RenewalOptions);
        ReplaceCollection(PaymentMethods, snapshot.PaymentMethods
            .OrderBy(method => method.IsYooKassa ? 0 : method.IsTelegramStars ? 1 : 2)
            .ThenBy(method => method.Name, StringComparer.CurrentCultureIgnoreCase));
        SelectedPaymentMethod = PaymentMethods.FirstOrDefault(method => method.IsYooKassa)
                                ?? PaymentMethods.FirstOrDefault(method => !method.IsTelegramStars)
                                ?? PaymentMethods.FirstOrDefault();
        ReplaceCollection(Tickets, snapshot.Tickets?.Items ?? []);
        _trialInfo = snapshot.Trial;
        OnPropertyChanged(nameof(TrialAvailable));
        OnPropertyChanged(nameof(TrialSummary));

        if (snapshot.Referral is { } referral)
        {
            ReferralLink = referral.ReferralLink;
            ReferralCode = referral.ReferralCode;
            ReferralSummary = L($"{referral.ActiveReferrals} активных · заработано {referral.TotalEarningsRubles:0.##} ₽", $"{referral.ActiveReferrals} active · earned {referral.TotalEarningsRubles:0.##} ₽");
            ReferralMetrics = L($"Всего {referral.TotalReferrals} · активных {referral.ActiveReferrals} · комиссия {referral.CommissionPercent:0.##}%", $"Total {referral.TotalReferrals} · active {referral.ActiveReferrals} · commission {referral.CommissionPercent:0.##}%");
        }
        else
        {
            ReferralLink = "";
            ReferralCode = "";
            ReferralSummary = L("Приглашайте друзей и получайте бонусы", "Invite friends and earn bonuses");
            ReferralMetrics = L("Реферальная программа недоступна", "Referral program unavailable");
        }
        GiftSummary = snapshot.Gifts is { Enabled: true } gifts
            ? L($"{gifts.TariffCount} тарифов · {gifts.PaymentMethodCount} способов оплаты", $"{gifts.TariffCount} plans · {gifts.PaymentMethodCount} payment methods")
            : L("Активация подарочного кода", "Gift code activation");
        TicketSummary = snapshot.Tickets is { } tickets ? L($"{tickets.Total} обращений", $"{tickets.Total} tickets") : L("Поддержка Paradise VPN", "Paradise VPN support");
        if (PaymentStatusText.StartsWith("Ожидаем", StringComparison.Ordinal) || PaymentStatusText.StartsWith("Awaiting", StringComparison.Ordinal))
            PaymentStatusText = L($"Баланс синхронизирован {DateTimeOffset.Now:HH:mm}", $"Balance synchronized {DateTimeOffset.Now:HH:mm}");
        LastAccountRefreshText = L($"Данные кабинета обновлены {DateTimeOffset.Now:dd.MM.yyyy · HH:mm}", $"Account data updated {DateTimeOffset.Now:MM/dd/yyyy · HH:mm}");
        OnPropertyChanged(nameof(HasReferralLink));

        if (CanUseVpn && refreshConfiguration && Uri.TryCreate(_subscriptionUrl, UriKind.Absolute, out var uri))
            await RefreshSubscriptionConfigurationAsync(uri, cancellationToken);
    }

    private void ApplyTelemetry(RealtimeTelemetrySnapshot telemetry)
    {
        LiveDownloadText = $"↓ {FormatRate(telemetry.DownloadBytesPerSecond)}";
        LiveUploadText = $"↑ {FormatRate(telemetry.UploadBytesPerSecond)}";
        ConnectionDurationText = telemetry.SessionDuration.ToString(@"hh\:mm\:ss");
        SessionTrafficText = telemetry.IsInterfaceDetected
            ? L($"За сессию: ↓ {FormatBytes(telemetry.SessionDownloadedBytes)} · ↑ {FormatBytes(telemetry.SessionUploadedBytes)}", $"Session: ↓ {FormatBytes(telemetry.SessionDownloadedBytes)} · ↑ {FormatBytes(telemetry.SessionUploadedBytes)}")
            : telemetry.State == VpnConnectionState.Connected
                ? L("Счётчики туннеля готовятся…", "Tunnel counters are preparing…")
                : L("За сессию: —", "Session: —");
        TelemetryStatusText = telemetry.IsInterfaceDetected
            ? L($"Живые данные · {telemetry.InterfaceName}", $"Live data · {telemetry.InterfaceName}")
            : telemetry.State == VpnConnectionState.Connected
                ? L("Подключено · ожидаем интерфейс ParadiseVPN", "Connected · waiting for ParadiseVPN interface")
                : L("Подключитесь, чтобы увидеть живые показатели", "Connect to view live metrics");
    }

    private static string FormatRate(double bytesPerSecond) => $"{FormatBytes((long)Math.Round(bytesPerSecond))}/с";

    private static string FormatBytes(long bytes)
    {
        string[] units = ["Б", "КБ", "МБ", "ГБ", "ТБ"];
        var value = Math.Max(0, bytes);
        var unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }
        return unitIndex == 0 ? $"{value} {units[unitIndex]}" : $"{value:0.#} {units[unitIndex]}";
    }

    private void SaveDomainRules() =>
        WriteRegistryString("DomainRoutingDomains", string.Join(';', _domainRules));

    private static string RuDomainNoun(int count)
    {
        var n = Math.Abs(count) % 100;
        var n1 = n % 10;
        if (n > 10 && n < 20) return "доменов";
        if (n1 == 1) return "домен";
        if (n1 is >= 2 and <= 4) return "домена";
        return "доменов";
    }

    private static string RuExcluded(int count)
    {
        var n = Math.Abs(count) % 100;
        var n1 = n % 10;
        if (n > 10 && n < 20) return "исключено";
        if (n1 == 1) return "исключён";
        if (n1 is >= 2 and <= 4) return "исключены";
        return "исключено";
    }

    private static string NormalizeDomain(string raw)
    {
        var value = raw.Trim().ToLowerInvariant();
        if (value.StartsWith("https://", StringComparison.Ordinal))
            value = value[8..];
        else if (value.StartsWith("http://", StringComparison.Ordinal))
            value = value[7..];
        var slash = value.IndexOf('/');
        if (slash >= 0)
            value = value[..slash];
        return value.Trim().TrimEnd('.');
    }

    private IReadOnlyList<string> ParseSelectedApplications()
    {
        if (!IsApplicationRoutingEnabled)
            return [];
        return SplitTunnelProcesses
            .Split(['\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Take(32)
            .ToArray();
    }

    private void CompleteSessionHistory()
    {
        if (_sessionStartedAt is not { } startedAt)
            return;
        var endedAt = DateTimeOffset.UtcNow;
        if (endedAt - startedAt >= TimeSpan.FromSeconds(2))
        {
            _sessionHistory.Append(new SessionHistoryEntry(
                startedAt,
                endedAt,
                SelectedLocationName,
                _lastSessionDownloadedBytes,
                _lastSessionUploadedBytes));
        }
        _sessionStartedAt = null;
        _lastSessionDownloadedBytes = 0;
        _lastSessionUploadedBytes = 0;
        RefreshSessionHistorySummary();
    }

    private void RefreshSessionHistorySummary()
    {
        var summary = SessionHistoryService.SummarizeWeek(_sessionHistory.Load(), DateTimeOffset.UtcNow);
        SessionHistorySummary = summary.Duration <= TimeSpan.Zero
            ? L("За неделю: нет завершённых сессий", "This week: no completed sessions")
            : L(
                $"За неделю: {summary.Duration.TotalHours:0.#} ч · ↓ {FormatBytes(summary.DownloadedBytes)} · ↑ {FormatBytes(summary.UploadedBytes)}",
                $"This week: {summary.Duration.TotalHours:0.#} h · ↓ {FormatBytes(summary.DownloadedBytes)} · ↑ {FormatBytes(summary.UploadedBytes)}");
    }

    private async Task LoadLegalConsentAsync()
    {
        try
        {
            _legalConsent = await _session.GetLegalConsentAsync(AppLanguage.IsEnglish ? "en" : "ru");
        }
        catch
        {
            _legalConsent = new LegalConsent();
        }
        OnPropertyChanged(nameof(LegalConsentRequired));
        OnPropertyChanged(nameof(LegalConsentPrechecked));
    }

    private async Task RefreshSubscriptionConfigurationAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (!CanUseVpn) { ClearVpnConfiguration(); return; }
        var generation = _accountGeneration;
        try
        {
            // Locations come from complete profiles, never from a second URI-only response.
            var json = await _subscriptionClient.GetXrayJsonAsync(uri, cancellationToken);
            if (generation != _accountGeneration || !CanUseVpn) return;
            _rawXrayJson = json;
            _subscriptionNodes = [];
        }
        catch (SubscriptionClient.DeviceLimitException exception)
        {
            if (generation != _accountGeneration) return;
            ClearVpnConfiguration();
            _configurationBlockReason = exception.Message;
            OnPropertyChanged(nameof(CanUseVpn));
            OnPropertyChanged(nameof(VpnAccessReason));
            throw;
        }
        catch
        {
            if (string.IsNullOrWhiteSpace(_rawXrayJson))
                ClearVpnConfiguration();
            throw;
        }
        RebuildLocations();
        LastRefreshText = L($"Обновлено {DateTimeOffset.Now:dd.MM.yyyy · HH:mm}", $"Updated {DateTimeOffset.Now:MM/dd/yyyy · HH:mm}");
    }

    public void TogglePinLocation(string locationId)
    {
        if (string.IsNullOrWhiteSpace(locationId))
            return;

        var location = Locations.FirstOrDefault(item => string.Equals(item.Id, locationId, StringComparison.OrdinalIgnoreCase));
        if (location is null || !location.CanPin)
            return;

        var key = PinKey(location);
        if (IsLocationPinned(location))
        {
            _pinnedLocationIds.Remove(location.Id);
            _pinnedLocationIds.Remove(key);
        }
        else
            _pinnedLocationIds.Add(key);

        SavePinnedLocations();

        var selectedId = SelectedLocation?.Id ?? _preferredLocationId;
        var reordered = OrderLocations(Locations.Select(ApplyLocationQuality)).ToArray();
        SyncLocationsCollection(reordered);
        SelectedLocation = Locations.FirstOrDefault(item => item.Id == selectedId) ?? Locations.FirstOrDefault();
        OnPropertyChanged(nameof(Locations));
    }

    private bool IsLocationPinned(VpnLocation location) =>
        _pinnedLocationIds.Contains(location.Id) || _pinnedLocationIds.Contains(PinKey(location));

    private static string PinKey(VpnLocation location)
    {
        var title = location.DisplayTitle.Trim();
        return title.Length == 0 ? location.Id : "name:" + title.ToLowerInvariant();
    }

    private void LoadPinnedLocations()
    {
        _pinnedLocationIds.Clear();
        var raw = ReadRegistryString("PinnedLocationIds", "");
        if (!string.IsNullOrWhiteSpace(raw))
        {
            foreach (var part in raw.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                _pinnedLocationIds.Add(part);
            }
        }
    }

    private void SavePinnedLocations()
    {
        WriteRegistryString("PinnedLocationIds", string.Join(";", _pinnedLocationIds));
    }

    private void SyncLocationsCollection(IReadOnlyList<VpnLocation> newItems)
    {
        if (Locations.Count == newItems.Count &&
            Locations.Select(loc => loc.Id).SequenceEqual(newItems.Select(loc => loc.Id), StringComparer.Ordinal))
        {
            for (var i = 0; i < newItems.Count; i++)
            {
                if (Locations[i] != newItems[i])
                    Locations[i] = newItems[i];
            }
            return;
        }

        var selectedId = SelectedLocation?.Id;
        ReplaceCollection(Locations, newItems);
        if (selectedId is not null)
            SelectedLocation = Locations.FirstOrDefault(loc => loc.Id == selectedId);
    }

    private void RebuildLocations()
    {
        if (string.IsNullOrWhiteSpace(_rawXrayJson))
            return;
        var parsed = OrderLocations(_configBuilder.ParseLocations(_rawXrayJson, _subscriptionNodes, _cabinetServers)
            .Select(ApplyLocationQuality))
            .ToArray();
        SyncLocationsCollection(parsed);
        SelectedLocation = Locations.FirstOrDefault(location => location.Id == _preferredLocationId)
            ?? (_preferredLocationId == "auto" ? Locations.FirstOrDefault(location => location.IsAutomatic) : null);
        UpdateAutoRouteExplanation();
        OnPropertyChanged(nameof(LocationCount));
        OnPropertyChanged(nameof(LocationCountText));
    }

    private async Task RefreshLocationQualityCoreAsync()
    {
        var candidates = Locations
            .Where(location => !location.IsAutomatic && !string.IsNullOrWhiteSpace(location.Address) && location.Port is > 0)
            .Take(64)
            .ToArray();
        if (candidates.Length == 0)
        {
            LocationQualityStatus = L("Нет доступных адресов для проверки", "No server addresses are available for checking");
            return;
        }

        LocationQualityStatus = L("Проверка задержки серверов...", "Checking server latency...");

        var results = await Task.WhenAll(candidates.Select(location => _locationQuality.CheckAsync(location)));
        foreach (var result in results)
            _locationQualityById[result.LocationId] = result;

        // In-place update: items do NOT reorder or jump upon ping
        for (var i = 0; i < Locations.Count; i++)
        {
            var current = Locations[i];
            var updated = ApplyLocationQuality(current);
            if (current != updated)
            {
                Locations[i] = updated;
            }
        }

        UpdateAutoRouteExplanation();

        var reachableCount = results.Count(result => result.IsReachable);
        LocationQualityStatus = L(
            $"Проверено {results.Length} · доступны {reachableCount} · {DateTimeOffset.Now:HH:mm}",
            $"Checked {results.Length} · available {reachableCount} · {DateTimeOffset.Now:HH:mm}");
    }

    private IOrderedEnumerable<VpnLocation> OrderLocations(IEnumerable<VpnLocation> locations) =>
        locations
            .OrderBy(location => location.IsAutomatic ? 0 : location.IsPinned ? 1 : 2)
            .ThenBy(location => location.Name, StringComparer.CurrentCultureIgnoreCase);

    private VpnLocation ApplyLocationQuality(VpnLocation location)
    {
        var isPinned = IsLocationPinned(location);
        return _locationQualityById.TryGetValue(location.Id, out var quality)
            ? location with
            {
                LatencyMs = quality.LatencyMs,
                IsReachable = quality.IsReachable,
                QualityCheckedAt = quality.CheckedAt,
                IsPinned = isPinned
            }
            : location with { IsPinned = isPinned };
    }

    private VpnLocation? GetRecommendedLocation() => Locations
        .Where(location => !location.IsAutomatic && location.IsReachable && location.LatencyMs is not null)
        .OrderBy(location => location.LatencyMs)
        .FirstOrDefault();

    private void UpdateAutoRouteExplanation()
    {
        AutoRouteExplanation = L("Маршрутизация по серверному профилю Auto", "Routing from the server Auto profile");
        OnPropertyChanged(nameof(SelectedLocationSubtitle));
    }

    private async Task RefreshDevicesAsync()
    {
        try
        {
            var response = await _session.RefreshDevicesAsync();
            ReplaceCollection(Devices, response.Devices);
            ClampReduceTarget();
            if (response.Limit > 0)
                DeviceUsage = L($"{response.Devices.Count} из {response.Limit} подключено", $"{response.Devices.Count} of {response.Limit} connected");
        }
        catch
        {
        }
    }

    private async Task RunBusyAsync(Func<Task> operation, bool logoutOnUnauthorized = false, bool clearNotices = true)
    {
        IsBusy = true;
        if (clearNotices)
            ClearNotices();
        try
        {
            await operation();
        }
        catch (OperationCanceledException exception)
        {
            SetError(string.IsNullOrWhiteSpace(exception.Message) || exception.Message == "The operation was canceled."
                ? L("Операция отменена.", "Operation canceled.")
                : exception.Message);
        }
        catch (CabinetApiException exception)
        {
            SetError(exception.Message);
            if (logoutOnUnauthorized && exception.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                await _session.LogoutAsync();
                IsAuthenticated = false;
            }
        }
        catch (Exception exception)
        {
            SetError(FriendlyError(exception));
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string FriendlyError(Exception exception) => exception switch
    {
        TimeoutException => exception.Message,
        FileNotFoundException => exception.Message,
        OperationCanceledException => L("Подключение отменено.", "Connection canceled."),
        _ when exception.Message == "The operation was canceled." => L("Операция отменена.", "Operation canceled."),
        _ => exception.Message
    };

    private void SetError(string message)
    {
        if (!string.IsNullOrEmpty(message) && !string.IsNullOrEmpty(SuccessMessage))
        {
            SuccessMessage = "";
            OnPropertyChanged(nameof(HasSuccess));
        }
        ErrorMessage = message;
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ConnectionSubtitle));
    }

    private void SetSuccess(string message)
    {
        if (!string.IsNullOrEmpty(message) && !string.IsNullOrEmpty(ErrorMessage))
        {
            ErrorMessage = "";
            OnPropertyChanged(nameof(HasError));
            OnPropertyChanged(nameof(ConnectionSubtitle));
        }
        SuccessMessage = message;
        OnPropertyChanged(nameof(HasSuccess));
    }

    private void ClampReduceTarget()
    {
        var floor = ReduceFloor;
        var ceiling = Math.Max(floor, CurrentDeviceLimit - 1);
        _reduceDeviceTargetLimit = Math.Clamp(_reduceDeviceTargetLimit, floor, ceiling);
        OnPropertyChanged(nameof(ReduceFloor));
        OnPropertyChanged(nameof(ReduceDeviceTargetLimit));
        OnPropertyChanged(nameof(ConnectedDeviceCount));
    }

    private static void ReplaceCollection<T>(ObservableCollection<T> collection, IEnumerable<T> items)
    {
        collection.Clear();
        foreach (var item in items)
            collection.Add(item);
    }

    private string ReadPreferredLocation()
    {
        try { return File.Exists(_selectionPath) ? File.ReadAllText(_selectionPath).Trim().TakeIfNotBlank() ?? "auto" : "auto"; }
        catch { return "auto"; }
    }

    private void SavePreferredLocation(string id)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_selectionPath)!);
            File.WriteAllText(_selectionPath, id);
        }
        catch
        {
        }
    }

    private static bool ReadAutoStart()
    {
        if (IsPackaged())
            return false;

        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        return key?.GetValue("ParadiseVPN") is string;
    }

    private async Task RefreshAutoStartAsync()
    {
        if (!IsPackaged())
            return;

        try
        {
            var startupTask = await StartupTask.GetAsync(StartupTaskId);
            Set(ref _autoStart, startupTask.State == StartupTaskState.Enabled, nameof(AutoStart));
        }
        catch
        {
            Set(ref _autoStart, false, nameof(AutoStart));
        }
    }

    private async Task WriteAutoStartAsync(bool enabled)
    {
        if (!IsPackaged())
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (enabled)
                key.SetValue("ParadiseVPN", $"\"{Environment.ProcessPath}\" --background", RegistryValueKind.String);
            else
                key.DeleteValue("ParadiseVPN", throwOnMissingValue: false);
            return;
        }

        try
        {
            var startupTask = await StartupTask.GetAsync(StartupTaskId);
            if (enabled)
                await startupTask.RequestEnableAsync();
            else
                startupTask.Disable();

            var isEnabled = startupTask.State == StartupTaskState.Enabled;
            Set(ref _autoStart, isEnabled, nameof(AutoStart));
            if (enabled && !isEnabled)
            {
                SetError(L(
                    "Автозапуск запрещён Windows. Разрешите Paradise VPN в Параметры → Приложения → Автозагрузка.",
                    "Windows blocked startup. Enable Paradise VPN in Settings → Apps → Startup."));
            }
        }
        catch
        {
            Set(ref _autoStart, false, nameof(AutoStart));
            SetError(L("Не удалось изменить автозапуск.", "Could not change startup behavior."));
        }
    }

    private static bool IsPackaged()
    {
        try
        {
            _ = Package.Current.Id.Name;
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static int ReadRegistryInt(string name, int fallback)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\ParadiseVPN");
            return key?.GetValue(name) switch
            {
                int value => value,
                string value when int.TryParse(value, out var parsed) => parsed,
                _ => fallback
            };
        }
        catch
        {
            return fallback;
        }
    }

    private static string ReadRegistryString(string name, string fallback)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\ParadiseVPN");
            return key?.GetValue(name)?.ToString() ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void WriteRegistryString(string name, string value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\ParadiseVPN", true);
            key.SetValue(name, value, RegistryValueKind.String);
        }
        catch
        {
        }
    }

    private static void WriteRegistryInt(string name, int value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\ParadiseVPN", true);
            key.SetValue(name, value, RegistryValueKind.DWord);
        }
        catch
        {
        }
    }

    private static string FormatRemaining(string? raw, int daysLeft, int hoursLeft, int minutesLeft)
    {
        var text = raw?.Trim() ?? "";
        var match = Regex.Match(text, @"^(?:(\d+)d)?\s*(?:(\d+)h)?\s*(?:(\d+)m)?$", RegexOptions.IgnoreCase);
        if (text.Length > 0 && match.Success && match.Groups.Cast<Group>().Skip(1).Any(group => group.Success))
        {
            var russian = JoinRemaining(
                match.Groups[1].Success ? $"{match.Groups[1].Value} дн." : null,
                match.Groups[2].Success ? $"{match.Groups[2].Value} ч." : null,
                match.Groups[3].Success ? $"{match.Groups[3].Value} мин." : null);
            var english = JoinRemaining(
                match.Groups[1].Success ? $"{match.Groups[1].Value}d" : null,
                match.Groups[2].Success ? $"{match.Groups[2].Value}h" : null,
                match.Groups[3].Success ? $"{match.Groups[3].Value}m" : null);
            if (russian.Length > 0)
                return L(russian, english);
        }

        if (daysLeft > 0 || hoursLeft > 0 || minutesLeft > 0)
        {
            var russian = JoinRemaining(
                daysLeft > 0 ? $"{daysLeft} дн." : null,
                hoursLeft > 0 ? $"{hoursLeft} ч." : null,
                minutesLeft > 0 ? $"{minutesLeft} мин." : null);
            var english = JoinRemaining(
                daysLeft > 0 ? $"{daysLeft}d" : null,
                hoursLeft > 0 ? $"{hoursLeft}h" : null,
                minutesLeft > 0 ? $"{minutesLeft}m" : null);
            if (russian.Length > 0)
                return L(russian, english);
        }

        return text.Length > 0 ? text : L("Срок не указан", "No expiration date");
    }

    private static string JoinRemaining(params string?[] parts) =>
        string.Join(" ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string L(string russian, string english) => AppLanguage.Text(russian, english);

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public event PropertyChangedEventHandler? PropertyChanged;

    public async ValueTask DisposeAsync()
    {
        _connectionCts?.Cancel();
        _connectionCts?.Dispose();
        await DisconnectTransportAsync();
        await _tunnel.DisposeAsync();
        await _proxy.DisposeAsync();
    }

    private static readonly string[] RequiredRuntimeFiles = ["xray.exe", "wintun.dll", "geoip.dat", "geosite.dat"];
}

internal static class StringExtensions
{
    public static string? TakeIfNotBlank(this string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
