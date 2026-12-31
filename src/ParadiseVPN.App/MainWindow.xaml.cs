using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using ParadiseVPN.App.ViewModels;
using ParadiseVPN.Core.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;
using UiDispatcherQueueTimer = Microsoft.UI.Dispatching.DispatcherQueueTimer;

namespace ParadiseVPN.App;

public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private const string VisualRegistryPath = @"Software\ParadiseVPN";
    private const double MinimumLogicalWidth = 680;
    private const double MinimumLogicalHeight = 520;

    private readonly MainViewModel _viewModel = new();
    private readonly UISettings _systemColors = new();
    private UiDispatcherQueueTimer? _refreshTimer;
    private UiDispatcherQueueTimer? _telemetryTimer;
    private UiDispatcherQueueTimer? _stateTimer;
    private readonly UiDispatcherQueueTimer _updateTimer;
    private TrayIcon? _tray;
    private CancellationTokenSource? _telegramPolling;
    private bool _stateDirty = true;
    private bool _webReady;
    private bool _dark;
    private bool _useSystemAccent;
    private string _systemAccent = "";
    private bool _enforcingMinimumSize;
    private bool _exitRequested;
    private bool _shutdownComplete;
    private int _networkChangeGeneration;
    private string _physicalNetwork = PhysicalNetworkFingerprint();

    public MainWindow()
    {
        InitializeComponent();
        _useSystemAccent = ReadVisualInt("UseSystemAccent", 0) != 0;
        ApplySystemAppearance();
        _systemColors.ColorValuesChanged += SystemColorsChanged;

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "ParadiseVPN.ico");
        if (File.Exists(iconPath))
        {
            try { AppWindow.SetIcon(iconPath); }
            catch (Exception exception) { StartupDiagnostics.Write("Window icon was not applied.", exception); }
        }

        try
        {
            var hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);
            var dpi = GetDpiForWindow(hwnd);
            var scale = dpi > 0 ? dpi / 96.0 : 1.0;
            var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            var width = Math.Min((int)Math.Ceiling(1180 * scale), workArea.Width);
            var height = Math.Min((int)Math.Ceiling(820 * scale), workArea.Height);
            AppWindow.MoveAndResize(new RectInt32(
                workArea.X + (workArea.Width - width) / 2,
                workArea.Y + (workArea.Height - height) / 2,
                width,
                height));
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("Initial window resize failed.", exception);
        }

        _refreshTimer = DispatcherQueue.CreateTimer();
        _refreshTimer.Tick += async (_, _) => await _viewModel.BackgroundRefreshAsync();
        _telemetryTimer = DispatcherQueue.CreateTimer();
        _telemetryTimer.Interval = TimeSpan.FromSeconds(1);
        _telemetryTimer.Tick += (_, _) => _viewModel.UpdateRealtimeTelemetry();
        _stateTimer = DispatcherQueue.CreateTimer();
        _stateTimer.Interval = TimeSpan.FromMilliseconds(80);
        _stateTimer.Tick += (_, _) =>
        {
            _stateTimer.Stop();
            PushState();
        };

        _updateTimer = DispatcherQueue.CreateTimer();
        _updateTimer.Interval = TimeSpan.FromHours(6);
        _updateTimer.Tick += async (_, _) => await _viewModel.CheckForUpdatesAsync(silent: true);

        try
        {
            _tray = new TrayIcon(
                iconPath,
                () => DispatcherQueue.TryEnqueue(ShowFromTray),
                () => DispatcherQueue.TryEnqueue(async () => await RunTrayActionAsync(ToggleFromTrayAsync)),
                () => DispatcherQueue.TryEnqueue(async () => await RunTrayActionAsync(CheckUpdatesFromTrayAsync)),
                () => DispatcherQueue.TryEnqueue(async () => await ExitAsync()),
                UpdateTrayMenu);
            UpdateTrayMenu();
        }
        catch (Exception exception)
        {
            _tray?.Dispose();
            _tray = null;
            StartupDiagnostics.Write("The notification area icon was not available.", exception);
        }

        NetworkChange.NetworkAddressChanged += NetworkAddressChanged;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        AppWindow.Closing += (sender, args) =>
        {
            if (_shutdownComplete)
                return;
            args.Cancel = true;
            if (_exitRequested)
                return;
            if (_tray is not null)
                AppWindow.Hide();
            else
                _ = ExitAsync();
        };
        Closed += (_, _) => _tray?.Dispose();
        AppWindow.Changed += (_, args) =>
        {
            if (args.DidSizeChange)
            {
                EnforceMinimumSize();
                SyncTitleBarHostHeight();
            }
        };
        Activated += async (_, _) =>
        {
            if (_webReady)
                return;
            _webReady = true;
            await StartAsync();
        };
    }

    internal void HideForAutostart()
    {
        if (_tray is not null)
            AppWindow.Hide();
    }

    internal void ShowFromTray()
    {
        if (_exitRequested)
            return;
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        AppWindow.Show();
        Activate();
    }

    private bool CanToggleFromTray => !_exitRequested &&
        (_viewModel.IsConnected || _viewModel.ConnectionState == VpnConnectionState.Connecting ||
            (_viewModel.CanUseVpn && !_viewModel.IsConnectionTransitioning && !_viewModel.IsBusy));

    private void UpdateTrayMenu() =>
        _tray?.UpdateMenu(AppLanguage.IsEnglish, _viewModel.ConnectionAction, _viewModel.ConnectionBadge,
            CanToggleFromTray, _viewModel.IsCheckingForUpdates);

    private async Task ToggleFromTrayAsync()
    {
        if (CanToggleFromTray)
            await _viewModel.ToggleConnectionAsync();
    }

    private async Task CheckUpdatesFromTrayAsync()
    {
        ShowFromTray();
        if (!_exitRequested)
            await _viewModel.CheckForUpdatesAsync();
    }

    private async Task RunTrayActionAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception exception) { StartupDiagnostics.Write("Tray action failed.", exception); }
    }

    private async Task ExitAsync()
    {
        if (_exitRequested)
            return;

        _exitRequested = true;
        NetworkChange.NetworkAddressChanged -= NetworkAddressChanged;
        _systemColors.ColorValuesChanged -= SystemColorsChanged;
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _refreshTimer?.Stop();
        _telemetryTimer?.Stop();
        _stateTimer?.Stop();
        _updateTimer.Stop();
        _telegramPolling?.Cancel();
        try { await _viewModel.DisposeAsync(); }
        catch (Exception exception) { StartupDiagnostics.Write("VPN shutdown failed.", exception); }
        finally
        {
            _shutdownComplete = true;
            Close();
        }
    }

    private void ConfigureUpdateTimer()
    {
        _updateTimer.Stop();
        if (!_exitRequested && _viewModel.AutoCheckUpdates)
            _updateTimer.Start();
    }

    private async Task StartAsync()
    {
        try
        {
            var userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ParadiseVPN",
                "WebView2");
            Directory.CreateDirectory(userDataFolder);
            var environment = await CoreWebView2Environment.CreateWithOptionsAsync(null, userDataFolder, null);
            await UiView.EnsureCoreWebView2Async(environment);
            var core = UiView.CoreWebView2 ?? throw new InvalidOperationException("WebView2 не создал окно интерфейса.");
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsPinchZoomEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            var uiRoot = Path.Combine(AppContext.BaseDirectory, "WebUI");
            core.SetVirtualHostNameToFolderMapping("paradise.vpn", uiRoot, CoreWebView2HostResourceAccessKind.Allow);
            core.NavigationStarting += (_, args) => args.Cancel = !IsLocalUi(args.Uri);
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.WebMessageReceived += WebMessageReceived;
            var indexPath = Path.Combine(uiRoot, "index.html");
            var uiVersion = File.Exists(indexPath) ? File.GetLastWriteTimeUtc(indexPath).Ticks.ToString() : "0";
            var theme = _dark ? "dark" : "light";
            core.Navigate($"https://paradise.vpn/index.html?v={uiVersion}&theme={theme}");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("WebView2 did not start.", exception);
        }

        await _viewModel.InitializeAsync();
        if (_exitRequested) return;
        ConfigureUpdateTimer();
        _viewModel.InitializeGiftPeriodOptions();
        _viewModel.RefreshRunningApplications();
        ConfigureRefreshTimer();
        ConfigureTelemetryTimer();
        MarkStateDirty();
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (e.PropertyName == nameof(MainViewModel.RefreshIntervalHours))
                ConfigureRefreshTimer();
            if (e.PropertyName is nameof(MainViewModel.IsAuthenticated) or nameof(MainViewModel.ShowShell))
                ConfigureRefreshTimer();
            if (_exitRequested)
                return;
            if (e.PropertyName == nameof(MainViewModel.ConnectionState))
                ConfigureTelemetryTimer();
            if (e.PropertyName is nameof(MainViewModel.ConnectionState) or nameof(MainViewModel.IsCheckingForUpdates))
                UpdateTrayMenu();
            if (e.PropertyName == nameof(MainViewModel.UpdatePrompt) && !AppWindow.IsVisible && _viewModel.IsUpdateAvailable)
            {
                var version = _viewModel.LatestVersion;
                _tray?.NotifyUpdate(
                    AppLanguage.IsEnglish ? $"Paradise VPN {version} is available" : $"Доступна Paradise VPN {version}",
                    AppLanguage.IsEnglish ? "Click to see what’s new and download." : "Нажмите, чтобы посмотреть изменения и скачать.");
            }
            MarkStateDirty();
        });
    }

    private void MarkStateDirty()
    {
        _stateDirty = true;
        if (_stateTimer is { IsRunning: false })
            _stateTimer.Start();
    }

    private void PushState()
    {
        if (!_stateDirty || UiView.CoreWebView2 is null)
            return;
        _stateDirty = false;
        UiView.CoreWebView2.PostWebMessageAsJson(UiSnapshot.State(_viewModel, _dark, _useSystemAccent, _systemAccent));
    }

    private static bool IsLocalUi(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && IsHttpsLink(uri) &&
        uri.Host == "paradise.vpn" && uri.IsDefaultPort && uri.AbsolutePath == "/index.html";

    private static bool IsHttpsLink(Uri uri) =>
        uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo);

    private void WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (!IsLocalUi(args.Source)) return;
        _ = HandleMessageAsync(args.WebMessageAsJson);
    }

    private async Task HandleMessageAsync(string json)
    {
        if (_exitRequested)
            return;
        int? id = null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var cmd = root.TryGetProperty("cmd", out var cmdNode) ? cmdNode.GetString() : null;
            if (root.TryGetProperty("id", out var idNode) && idNode.TryGetInt32(out var parsed))
                id = parsed;
            if (string.IsNullOrWhiteSpace(cmd))
                return;

            switch (cmd)
            {
                case "onboarding":
                    _viewModel.CompleteOnboarding();
                    break;
                case "login":
                    await _viewModel.LoginAsync(Text(root, "email"), Text(root, "password"));
                    break;
                case "forgotPassword":
                    await _viewModel.RequestPasswordResetAsync(Text(root, "email"));
                    break;
                case "register":
                    await _viewModel.RegisterAsync(Text(root, "name"), Text(root, "email"), Text(root, "password"), Text(root, "confirm"), Bool(root, "legal"));
                    break;
                case "telegram":
                    await BeginTelegramAsync();
                    break;
                case "toggle":
                    await _viewModel.ToggleConnectionAsync();
                    break;
                case "mode":
                    _viewModel.SetVpnConnectionMode(Text(root, "mode") == "proxy" ? VpnConnectionMode.Proxy : VpnConnectionMode.Tun);
                    break;
                case "selectLocation":
                    await _viewModel.SelectLocationAsync(Text(root, "locationId"));
                    break;
                case "pinLocation":
                    _viewModel.TogglePinLocation(Text(root, "locationId"));
                    break;
                case "refresh":
                    await _viewModel.RefreshAsync();
                    break;
                case "ping":
                    await _viewModel.RefreshLocationQualityAsync();
                    break;
                case "renew":
                    var days = Int(root, "days");
                    var option = _viewModel.RenewalOptions.FirstOrDefault(item => item.PeriodDays == days);
                    if (option is not null)
                        await _viewModel.RenewAsync(option);
                    break;
                case "purchaseOptions":
                    await _viewModel.LoadPurchaseOptionsAsync();
                    break;
                case "purchaseTariff":
                    await _viewModel.PurchaseTariffAsync(Long(root, "tariffId"), Int(root, "days"));
                    if (_viewModel.HasError) throw new InvalidOperationException(_viewModel.ErrorMessage);
                    break;
                case "autopay":
                    await _viewModel.SetAutopayAsync(Bool(root, "enabled"));
                    break;
                case "trial":
                    await _viewModel.ActivateTrialAsync();
                    break;
                case "deviceCount":
                    _viewModel.AddDeviceCount += Int(root, "delta");
                    await _viewModel.RefreshDeviceLimitsAsync();
                    break;
                case "setDeviceCount":
                    _viewModel.AddDeviceCount = Int(root, "count");
                    await _viewModel.RefreshDeviceLimitsAsync();
                    break;
                case "prepareDevices":
                    _viewModel.PrepareDeviceLimits();
                    break;
                case "buyDevices":
                    await _viewModel.BuyAdditionalDevicesAsync();
                    break;
                case "reduceDeviceCount":
                    _viewModel.ReduceDeviceTargetLimit += Int(root, "delta");
                    break;
                case "reduceDevices":
                    await _viewModel.DecreaseDeviceLimitAsync();
                    break;
                case "revoke":
                    await _viewModel.RevokeSubscriptionAsync();
                    break;
                case "renameDevice":
                    var device = _viewModel.Devices.FirstOrDefault(item => item.Hwid == Text(root, "hwid"));
                    if (device is not null)
                        await _viewModel.RenameDeviceAsync(device, Text(root, "name"));
                    break;
                case "deleteDevice":
                    var removing = _viewModel.Devices.FirstOrDefault(item => item.Hwid == Text(root, "hwid"));
                    if (removing is not null)
                        await _viewModel.DeleteDeviceAsync(removing);
                    break;
                case "paymentMethod":
                    _viewModel.SelectedPaymentMethod = _viewModel.PaymentMethods.FirstOrDefault(item => item.Id == Text(root, "id"));
                    break;
                case "topup":
                    var requestedPayment = _viewModel.PaymentMethods.FirstOrDefault(item => item.Id == Text(root, "paymentId"))
                                           ?? _viewModel.SelectedPaymentMethod;
                    _viewModel.SelectedPaymentMethod = requestedPayment;
                    var uri = await _viewModel.CreateTopUpAsync(Decimal(root, "amount"), requestedPayment);
                    if (uri is not null && IsHttpsLink(uri))
                        await Launcher.LaunchUriAsync(uri);
                    break;
                case "promo":
                    await _viewModel.ActivatePromoAsync(Text(root, "code"));
                    break;
                case "giftTab":
                    await _viewModel.SetGiftTabAsync(Text(root, "tab"));
                    break;
                case "giftPeriod":
                    _viewModel.SelectedGiftPeriodDays = Int(root, "days");
                    break;
                case "giftPay":
                    _viewModel.GiftPaymentSource = Text(root, "source");
                    break;
                case "buyGift":
                    var payment = await _viewModel.BuyGiftAsync();
                    if (Uri.TryCreate(payment, UriKind.Absolute, out var paymentUri) && IsHttpsLink(paymentUri))
                        await Launcher.LaunchUriAsync(paymentUri);
                    break;
                case "activateGift":
                    await _viewModel.ActivateGiftAsync(Text(root, "code"));
                    break;
                case "createTicket":
                    await _viewModel.CreateTicketAsync(Text(root, "title"), Text(root, "message"));
                    break;
                case "ticket":
                    await ReplyTicketAsync(id, Long(root, "ticketId"));
                    return;
                case "replyTicket":
                    await _viewModel.SendTicketMessageAsync(Long(root, "ticketId"), Text(root, "message"));
                    break;
                case "copy":
                    CopyRequested(Text(root, "what"), Text(root, "text"));
                    break;
                case "open":
                    await OpenTargetAsync(Text(root, "target"));
                    break;
                case "systemAccent":
                    _useSystemAccent = Bool(root, "enabled");
                    WriteVisualInt("UseSystemAccent", _useSystemAccent ? 1 : 0);
                    break;
                case "language":
                    AppLanguage.Set(Text(root, "tag"));
                    break;
                case "autoStart":
                    _viewModel.AutoStart = Bool(root, "enabled");
                    break;
                case "autoUpdates":
                    var enableUpdates = Bool(root, "enabled");
                    var wasEnabled = _viewModel.AutoCheckUpdates;
                    _viewModel.AutoCheckUpdates = enableUpdates;
                    ConfigureUpdateTimer();
                    if (enableUpdates && !wasEnabled)
                        _ = _viewModel.CheckForUpdatesAsync(silent: true);
                    break;
                case "refreshOnLaunch":
                    _viewModel.RefreshOnLaunch = Bool(root, "enabled");
                    break;
                case "refreshHours":
                    _viewModel.RefreshIntervalHours = Int(root, "hours");
                    ConfigureRefreshTimer();
                    break;
                case "dns":
                    _viewModel.DnsProfile = (DnsProfile)Int(root, "profile");
                    break;
                case "routing":
                    _viewModel.IsApplicationRoutingEnabled = Bool(root, "enabled");
                    break;
                case "fragmentation":
                    _viewModel.Fragmentation = ParadiseVPN.Core.Vpn.FragmentationOptions.Create(
                        Bool(root, "enabled"), Text(root, "packets"), Text(root, "length"), Text(root, "interval"))
                        ?? throw new ArgumentException("Invalid fragmentation settings.");
                    break;
                case "blockAdsAndTrackers":
                    _viewModel.BlockAdsAndTrackers = Bool(root, "enabled");
                    break;
                case "domainRouting":
                    _viewModel.IsDomainRoutingEnabled = Bool(root, "enabled");
                    break;
                case "domainMode":
                    _viewModel.IsDomainWhitelist = Bool(root, "whitelist");
                    break;
                case "domainAdd":
                    _viewModel.AddDomain(Text(root, "domain"));
                    break;
                case "domainRemove":
                    _viewModel.RemoveDomain(Text(root, "domain"));
                    break;
                case "routingMode":
                    _viewModel.ApplicationRoutingMode = Int(root, "mode") == 1
                        ? ApplicationRoutingMode.DirectBlockList
                        : ApplicationRoutingMode.VpnAllowList;
                    break;
                case "refreshApps":
                    _viewModel.RefreshRunningApplications();
                    break;
                case "appSelected":
                    var app = _viewModel.RunningApplications.FirstOrDefault(item =>
                        item.ExecutablePath.Equals(Text(root, "path"), StringComparison.OrdinalIgnoreCase));
                    if (app is not null)
                        app.IsSelected = Bool(root, "selected");
                    break;
                case "applyRouting":
                    await _viewModel.ApplyRoutingAsync();
                    break;
                case "diagnostics":
                    await _viewModel.RunDiagnosticsAsync();
                    break;
                case "openLogs":
                    Directory.CreateDirectory(_viewModel.DiagnosticsDirectory);
                    Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = $"\"{_viewModel.DiagnosticsDirectory}\"", UseShellExecute = true });
                    break;
                case "checkUpdates":
                    await _viewModel.CheckForUpdatesAsync();
                    break;
                case "showUpdate":
                    _viewModel.ShowUpdateDetails();
                    break;
                case "openUpdate":
                    var update = string.IsNullOrWhiteSpace(_viewModel.UpdateDownloadUrl) ? _viewModel.UpdateHtmlUrl : _viewModel.UpdateDownloadUrl;
                    if (!_viewModel.IsUpdateAvailable ||
                        !Uri.TryCreate(update, UriKind.Absolute, out var updateUri) ||
                        updateUri.Scheme != Uri.UriSchemeHttps ||
                        !await Launcher.LaunchUriAsync(updateUri))
                        throw new InvalidOperationException(AppLanguage.IsEnglish
                            ? "Could not open the update link." : "Не удалось открыть ссылку на обновление.");
                    break;
                case "logout":
                    _telegramPolling?.Cancel();
                    _telemetryTimer?.Stop();
                    await _viewModel.LogoutAsync();
                    break;
                case "clearNotice":
                    _viewModel.ClearNotices();
                    break;
            }

            if (id is not null)
                Reply(id.Value, true, "");
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("Web command failed.", exception);
            if (id is not null)
                Reply(id.Value, false, exception.Message);
        }
        finally
        {
            MarkStateDirty();
        }
    }

    private async Task ReplyTicketAsync(int? requestId, long ticketId)
    {
        var detail = await _viewModel.GetTicketAsync(ticketId);
        if (requestId is null)
            return;
        if (detail is null)
        {
            Reply(requestId.Value, false, "Обращение не открылось");
            return;
        }
        var extra = JsonSerializer.Serialize(new
        {
            title = detail.Title,
            blocked = detail.IsReplyBlocked,
            messages = detail.SafeMessages.Select(item => new { author = item.AuthorLabel, text = item.DisplayText, admin = item.IsFromAdmin })
        }, UiSnapshot.Json);
        ReplyRaw(requestId.Value, true, "", extra);
    }

    private async Task BeginTelegramAsync()
    {
        _telegramPolling?.Cancel();
        var deepLink = await _viewModel.BeginTelegramLoginAsync();
        if (deepLink is null)
            return;
        await Launcher.LaunchUriAsync(deepLink.Uri);
        _telegramPolling = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await _viewModel.CompleteTelegramLoginAsync(deepLink.Token, _telegramPolling.Token);
    }

    private async Task OpenTargetAsync(string target)
    {
        var url = target switch
        {
            "cabinet" => "https://cabinet.paradisevpn.su/",
            "news" => "https://t.me/para_dise_vpn",
            "bot" => "https://t.me/paradise_vpn_bot",
            "terms" => _viewModel.TermsUrl,
            "privacy" => _viewModel.PrivacyUrl,
            _ => ""
        };
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && IsHttpsLink(uri))
            await Launcher.LaunchUriAsync(uri);
    }

    private void CopyRequested(string what, string text)
    {
        var value = what switch
        {
            "referral" => _viewModel.ReferralLink,
            "subscription" => _viewModel.SubscriptionLink,
            "hwid" => _viewModel.Hwid,
            _ => text
        };
        if (string.IsNullOrWhiteSpace(value))
            return;
        var package = new DataPackage();
        package.SetText(value);
        Clipboard.SetContent(package);
        Clipboard.Flush();
    }

    private void Reply(int id, bool ok, string message) =>
        ReplyRaw(id, ok, message, "null");

    private void ReplyRaw(int id, bool ok, string message, string extraJson)
    {
        if (UiView.CoreWebView2 is null)
            return;
        var payload = $"{{\"type\":\"result\",\"id\":{id},\"ok\":{(ok ? "true" : "false")},\"message\":{JsonSerializer.Serialize(message)},\"extra\":{extraJson}}}";
        UiView.CoreWebView2.PostWebMessageAsJson(payload);
    }

    private void SystemColorsChanged(UISettings sender, object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_exitRequested)
                return;

            ApplySystemAppearance();
            MarkStateDirty();
        });
    }

    private void ApplySystemAppearance()
    {
        var foreground = _systemColors.GetColorValue(UIColorType.Foreground);
        _dark = (5 * foreground.G + 2 * foreground.R + foreground.B) > 8 * 128;
        var accent = _systemColors.GetColorValue(UIColorType.Accent);
        _systemAccent = $"#{accent.R:X2}{accent.G:X2}{accent.B:X2}";

        RootGrid.RequestedTheme = _dark ? ElementTheme.Dark : ElementTheme.Light;
        RootGrid.Background = new SolidColorBrush(_dark
            ? Color.FromArgb(255, 5, 5, 5)
            : Color.FromArgb(255, 244, 238, 229));
        ApplyNativeTitleBar();
    }

    private void ApplyNativeTitleBar()
    {
        var titleBar = AppWindow.TitleBar;
        var windows11 = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && AppWindowTitleBar.IsCustomizationSupported();
        if (windows11)
        {
            ExtendsContentIntoTitleBar = true;
            titleBar.ExtendsContentIntoTitleBar = true;
            titleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
            titleBar.PreferredTheme = _dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
            var transparent = Color.FromArgb(0, 0, 0, 0);
            var foreground = _dark ? Color.FromArgb(255, 213, 204, 193) : Color.FromArgb(255, 39, 33, 29);
            var inactive = _dark ? Color.FromArgb(255, 180, 180, 180) : Color.FromArgb(255, 110, 108, 104);
            titleBar.BackgroundColor = transparent;
            titleBar.InactiveBackgroundColor = transparent;
            titleBar.ForegroundColor = foreground;
            titleBar.InactiveForegroundColor = inactive;
            titleBar.ButtonBackgroundColor = transparent;
            titleBar.ButtonInactiveBackgroundColor = transparent;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonInactiveForegroundColor = inactive;
            TitleBarText.Foreground = new SolidColorBrush(foreground);
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "BrandMarkCompact.png");
            if (File.Exists(iconPath))
                TitleBarIcon.Source = new BitmapImage(new Uri(iconPath));
            SetTitleBar(TitleBarHost);
            SyncTitleBarHostHeight();
            return;
        }

        SystemBackdrop = null;
        TitleBarHost.Height = 0;
        ExtendsContentIntoTitleBar = false;
        titleBar.ExtendsContentIntoTitleBar = false;
        titleBar.PreferredTheme = _dark ? TitleBarTheme.Dark : TitleBarTheme.Light;
        try
        {
            if (AppWindow.Presenter is OverlappedPresenter presenter)
                presenter.SetBorderAndTitleBar(true, true);
        }
        catch (Exception exception)
        {
            StartupDiagnostics.Write("The system title bar was not restored.", exception);
        }
    }

    private void SyncTitleBarHostHeight()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || !AppWindow.TitleBar.ExtendsContentIntoTitleBar)
        {
            TitleBarHost.Height = 0;
            return;
        }

        var reported = AppWindow.TitleBar.Height;
        double scale = 1;
        if (TitleBarHost.XamlRoot is { RasterizationScale: > 0 } root)
            scale = root.RasterizationScale;
        else
        {
            var hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);
            var dpi = GetDpiForWindow(hwnd);
            if (dpi > 0)
                scale = dpi / 96.0;
        }

        TitleBarHost.Height = reported > 0 ? reported / scale : 32;
    }

    private void NetworkAddressChanged(object? sender, EventArgs args)
    {
        var current = PhysicalNetworkFingerprint();
        if (Interlocked.Exchange(ref _physicalNetwork, current) != current) QueueNetworkRecovery();
    }
    private static string PhysicalNetworkFingerprint()
    {
        try
        {
            return string.Join(";", NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                    adapter.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 &&
                    !adapter.Name.Contains("Paradise", StringComparison.OrdinalIgnoreCase) &&
                    !adapter.Description.Contains("Wintun", StringComparison.OrdinalIgnoreCase))
                .Select(adapter => adapter.Id + ":" + string.Join(",", adapter.GetIPProperties().UnicastAddresses
                    .Select(address => address.Address.ToString()).Order()))
                .Order());
        }
        catch { return ""; }
    }
    private void QueueNetworkRecovery()
    {
        DispatcherQueue.TryEnqueue(async () =>
        {
            if (_exitRequested || !_viewModel.IsConnected) return;
            var generation = ++_networkChangeGeneration;
            await Task.Delay(1500);
            if (generation != _networkChangeGeneration || _exitRequested) return;
            try { await _viewModel.RecoverNetworkAsync(); }
            catch (Exception exception) { StartupDiagnostics.Write("Network recovery failed.", exception); }
        });
    }

    private void ConfigureRefreshTimer()
    {
        var timer = _refreshTimer;
        if (timer is null)
            return;
        timer.Stop();
        if (!_viewModel.IsAuthenticated || _viewModel.RefreshIntervalHours <= 0)
            return;
        timer.Interval = TimeSpan.FromMinutes(_viewModel.RefreshIntervalHours);
        timer.Start();
    }

    private void ConfigureTelemetryTimer()
    {
        var timer = _telemetryTimer;
        if (timer is null)
            return;
        timer.Stop();
        if (_viewModel.IsAuthenticated && _viewModel.IsConnected)
            timer.Start();
    }

    private void EnforceMinimumSize()
    {
        if (_enforcingMinimumSize)
            return;
        var hwnd = Win32Interop.GetWindowFromWindowId(AppWindow.Id);
        var dpi = GetDpiForWindow(hwnd);
        var scale = dpi > 0 ? dpi / 96.0 : 1.0;
        var minimumWidth = (int)Math.Ceiling(MinimumLogicalWidth * scale);
        var minimumHeight = (int)Math.Ceiling(MinimumLogicalHeight * scale);
        var current = AppWindow.Size;
        if (current.Width >= minimumWidth && current.Height >= minimumHeight)
            return;
        _enforcingMinimumSize = true;
        AppWindow.Resize(new SizeInt32(Math.Max(current.Width, minimumWidth), Math.Max(current.Height, minimumHeight)));
        _enforcingMinimumSize = false;
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static bool Bool(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True;

    private static int Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

    private static long Long(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;

    private static decimal Decimal(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetDecimal(out var number) ? number : 0;

    private static int ReadVisualInt(string name, int fallback)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(VisualRegistryPath);
            return key?.GetValue(name) is int value ? value : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void WriteVisualInt(string name, int value)
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(VisualRegistryPath, true);
            key?.SetValue(name, value, Microsoft.Win32.RegistryValueKind.DWord);
        }
        catch
        {
        }
    }
}
