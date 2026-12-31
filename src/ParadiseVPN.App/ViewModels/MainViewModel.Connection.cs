using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Services;
using ParadiseVPN.Core.Vpn;

namespace ParadiseVPN.App.ViewModels;

public sealed partial class MainViewModel
{
    private readonly SemaphoreSlim _transportGate = new(1, 1);
    private CancellationTokenSource? _connectionCts;
    private ConnectivityProbe? _activeProbe;
    private bool _waitingForRoute;
    private DateTimeOffset _restartWindow;
    private int _transportRestarts;

    public Task ToggleConnectionAsync() => ConnectionState switch
    {
        VpnConnectionState.Connecting or VpnConnectionState.Connected => DisconnectAsync(),
        VpnConnectionState.Disconnecting => Task.CompletedTask,
        _ when IsBusy => Task.CompletedTask,
        _ => StartConnectionAsync(SelectedLocation?.Id ?? _preferredLocationId)
    };

    public void SelectLocationFromQuickAction(string locationId)
    {
        if (!IsConnectionTransitioning && !IsConnected && FindLocation(locationId) is { } location)
            SelectedLocation = location;
    }

    public Task SelectLocationAsync(string locationId)
    {
        if (!CanUseVpn || IsConnectionTransitioning || IsBusy || FindLocation(locationId) is not { } location ||
            location.Id == SelectedLocation?.Id) return Task.CompletedTask;
        if (IsConnected) return StartConnectionAsync(location.Id);
        SelectedLocation = location;
        return Task.CompletedTask;
    }

    public Task ApplyRoutingAsync() => IsConnected && !IsBusy && SelectedLocation is { } location
        ? StartConnectionAsync(location.Id) : Task.CompletedTask;

    public Task RecoverNetworkAsync() => ApplyRoutingAsync();

    private void CancelConnection(bool keepProbe = false)
    {
        var owner = _connectionCts;
        _connectionCts = null;
        owner?.Cancel();
        owner?.Dispose();
        if (!keepProbe) _activeProbe = null;
    }

    private async Task StartConnectionAsync(string requestedId, bool recovering = false)
    {
        ClearNotices();
        CompleteSessionHistory();
        if (!recovering) { _restartWindow = DateTimeOffset.UtcNow; _transportRestarts = 0; }
        var previous = SelectedLocation;
        CancelConnection(keepProbe: true);
        var owner = _connectionCts = new CancellationTokenSource();
        var token = owner.Token;
        _waitingForRoute = false;
        ConnectionState = VpnConnectionState.Connecting;

        try
        {
            await LoadAccountAsync(token, refreshConfiguration: false);
            token.ThrowIfCancellationRequested();
            if (!CanUseVpn) throw new InvalidOperationException(VpnAccessReason);
            if (!Uri.TryCreate(_subscriptionUrl, UriKind.Absolute, out var uri))
                throw new InvalidOperationException(L("Обновите подписку для подключения.", "Refresh your subscription to connect."));

            var raw = await RefreshSubscriptionConfigurationAsync(uri, token);
            token.ThrowIfCancellationRequested();
            var location = FindLocation(requestedId) ?? throw new InvalidOperationException(
                L("Локация изменилась. Выберите сервер заново.", "The server list has changed. Select a location again."));
            var probe = new ConnectivityProbe();
            var mode = VpnConnectionMode;
            var applications = ParseSelectedApplications();
            var applicationMode = ApplicationRoutingMode;
            var domainsEnabled = IsDomainRoutingEnabled;
            var whitelist = IsDomainWhitelist;
            var domains = _domainRules.ToArray();
            var blockAds = BlockAdsAndTrackers;
            var fragmentation = Fragmentation;
            var config = await Task.Run(() => _configBuilder.Build(raw, location, DnsProfile.Automatic, applicationMode,
                applications, connectionMode: mode, domainRoutingEnabled: domainsEnabled, domainRoutingWhitelist: whitelist,
                domainRules: domains, blockAdsAndTrackers: blockAds, fragmentation: fragmentation, probe: probe), token);

            await _transportGate.WaitAsync(token);
            try
            {
                if (_activeProbe is not null && (_tunnel.IsConnected || _proxy.IsRunning))
                {
                    var runtime = Path.Combine(AppContext.BaseDirectory, "Xray");
                    if (!await XrayProcessControl.ValidateConfigAsync(Path.Combine(runtime, "xray.exe"), runtime, config, token))
                        throw new InvalidOperationException(L("Xray отклонил новый профиль.", "Xray rejected the replacement profile."));
                }
                token.ThrowIfCancellationRequested();
                _activeProbe = null;
                await DisconnectTransportCoreAsync();
                token.ThrowIfCancellationRequested();
                if (mode == VpnConnectionMode.Proxy) await _proxy.ConnectAsync(config, token);
                else await _tunnel.ConnectAsync(config, token);
                token.ThrowIfCancellationRequested();
                _activeProbe = probe;
                SelectedLocation = location;
            }
            finally { _transportGate.Release(); }

            _ = MonitorRouteAsync(owner, probe, mode);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (_connectionCts != owner) return;
            if (!_session.HasStoredSession && IsAuthenticated)
            {
                await EndSessionAsync(authExpired: true);
                return;
            }
            if (CanUseVpn && _activeProbe is { } existing && previous is not null)
            {
                SelectedLocation = previous;
                SetError(FriendlyError(exception));
                _ = MonitorRouteAsync(owner, existing, VpnConnectionMode);
            }
            else await DisconnectAsync(FriendlyError(exception));
        }
    }

    private async Task MonitorRouteAsync(CancellationTokenSource owner, ConnectivityProbe probe, VpnConnectionMode mode)
    {
        var token = owner.Token;
        var failures = 0;
        var next = DateTimeOffset.MinValue;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var running = mode == VpnConnectionMode.Proxy ? _proxy.IsRunning : await _tunnel.CheckRunningAsync();
                token.ThrowIfCancellationRequested();
                if (!running)
                {
                    if (DateTimeOffset.UtcNow - _restartWindow > TimeSpan.FromMinutes(30))
                    {
                        _restartWindow = DateTimeOffset.UtcNow;
                        _transportRestarts = 0;
                    }
                    if (++_transportRestarts > 8)
                        throw new InvalidOperationException(L("Процесс VPN остановлен. Подключитесь повторно.", "VPN stopped. Connect again."));

                    // Keep the existing recovery behavior for a stopped process.
                    // Failed HTTPS checks on a running core should not restart it.
                    CompleteSessionHistory();
                    _waitingForRoute = true;
                    ConnectionState = VpnConnectionState.Connecting;
                    await Task.Delay(TimeSpan.FromSeconds(2), token);
                    await StartConnectionAsync(SelectedLocation?.Id ?? _preferredLocationId, recovering: true);
                    return;
                }
                if (DateTimeOffset.UtcNow >= next)
                {
                    var deliveryReady = mode == VpnConnectionMode.Proxy
                        ? SystemProxySettings.IsActive(LocalProxyHost.Endpoint)
                        : RealtimeTelemetryService.IsTunnelAdapterReady();
                    var reachable = deliveryReady && await probe.CheckAsync(token);
                    token.ThrowIfCancellationRequested();
                    if (reachable)
                    {
                        failures = 0;
                        if (!IsConnected)
                        {
                            _waitingForRoute = false;
                            ConnectionState = VpnConnectionState.Connected;
                            _sessionStartedAt = DateTimeOffset.UtcNow;
                            DiagnosticsSummary = L("Проверка HTTPS через VPN прошла.", "HTTPS check through VPN passed.");
                            _ = RefreshDevicesAsync(token);
                        }
                    }
                    else if (++failures >= 2 || !IsConnected)
                    {
                        CompleteSessionHistory();
                        _waitingForRoute = true;
                        ConnectionState = VpnConnectionState.Connecting;
                        DiagnosticsSummary = ConnectionSubtitle;
                        OnPropertyChanged(nameof(ConnectionSubtitle));
                    }
                    next = DateTimeOffset.UtcNow.AddSeconds(reachable ? 30 : 4);
                }
                await Task.Delay(TimeSpan.FromSeconds(2), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (_connectionCts == owner) await DisconnectAsync(FriendlyError(exception));
        }
    }

    private async Task DisconnectTransportCoreAsync()
    {
        try { await _proxy.DisconnectAsync(); }
        finally { await _tunnel.DisconnectAsync(); }
    }

    private async Task StopTransportAsync()
    {
        await _transportGate.WaitAsync();
        try { await DisconnectTransportCoreAsync(); }
        finally { _transportGate.Release(); }
    }

    private async Task DisconnectAsync(string? error = null)
    {
        if (ConnectionState == VpnConnectionState.Disconnecting) return;
        CancelConnection();
        CompleteSessionHistory();
        ConnectionState = VpnConnectionState.Disconnecting;
        if (error is null) ClearNotices();
        try { await StopTransportAsync(); }
        catch (Exception exception) { error ??= FriendlyError(exception); }
        ConnectionState = error is null ? VpnConnectionState.Disconnected : VpnConnectionState.Error;
        if (error is not null) SetError(error);
    }
}
