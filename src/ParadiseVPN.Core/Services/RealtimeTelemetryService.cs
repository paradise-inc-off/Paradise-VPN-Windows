using System.Net.NetworkInformation;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.Core.Services;

public sealed record RealtimeTelemetrySnapshot(
    VpnConnectionState State,
    DateTimeOffset SampledAt,
    TimeSpan SessionDuration,
    long SessionDownloadedBytes,
    long SessionUploadedBytes,
    double DownloadBytesPerSecond,
    double UploadBytesPerSecond,
    bool IsInterfaceDetected,
    string? InterfaceName)
{
    public static RealtimeTelemetrySnapshot Empty(VpnConnectionState state, DateTimeOffset sampledAt) =>
        new(state, sampledAt, TimeSpan.Zero, 0, 0, 0, 0, false, null);
}

/// <summary>
/// Reads aggregate counters from the local TUN adapter created by Xray.
/// No browsing destinations, DNS requests, or per-connection details leave the device.
/// </summary>
public sealed class RealtimeTelemetryService
{
    private const string TunnelAdapterName = "ParadiseVPN";
    private DateTimeOffset? _connectedAt;
    private DateTimeOffset? _previousSampledAt;
    private long? _previousReceivedBytes;
    private long? _previousSentBytes;
    private long? _sessionInitialReceivedBytes;
    private long? _sessionInitialSentBytes;
    private string? _interfaceId;

    public void BeginSession()
    {
        ResetCounters();
        _connectedAt = DateTimeOffset.UtcNow;
    }

    public void EndSession()
    {
        ResetCounters();
        _connectedAt = null;
    }

    public RealtimeTelemetrySnapshot Sample(VpnConnectionState state)
    {
        var sampledAt = DateTimeOffset.UtcNow;
        if (state != VpnConnectionState.Connected)
            return RealtimeTelemetrySnapshot.Empty(state, sampledAt);

        _connectedAt ??= sampledAt;
        NetworkInterface? adapter;
        IPInterfaceStatistics? statistics;
        try
        {
            adapter = FindTunnelAdapter();
            statistics = adapter?.GetIPStatistics();
        }
        catch (NetworkInformationException)
        {
            adapter = null;
            statistics = null;
        }
        catch (InvalidOperationException)
        {
            adapter = null;
            statistics = null;
        }

        if (adapter is null || statistics is null)
        {
            _previousSampledAt = sampledAt;
            _previousReceivedBytes = null;
            _previousSentBytes = null;
            return new RealtimeTelemetrySnapshot(
                state,
                sampledAt,
                sampledAt - _connectedAt.Value,
                0,
                0,
                0,
                0,
                false,
                null);
        }

        var receivedBytes = statistics.BytesReceived;
        var sentBytes = statistics.BytesSent;
        var interfaceChanged = !string.Equals(_interfaceId, adapter.Id, StringComparison.Ordinal);
        if (interfaceChanged || _sessionInitialReceivedBytes is null || _sessionInitialSentBytes is null)
        {
            _interfaceId = adapter.Id;
            _sessionInitialReceivedBytes = receivedBytes;
            _sessionInitialSentBytes = sentBytes;
            _previousReceivedBytes = receivedBytes;
            _previousSentBytes = sentBytes;
            _previousSampledAt = sampledAt;
        }

        var elapsed = Math.Max(0.001, (sampledAt - (_previousSampledAt ?? sampledAt)).TotalSeconds);
        var downloadedDelta = Math.Max(0, receivedBytes - (_previousReceivedBytes ?? receivedBytes));
        var uploadedDelta = Math.Max(0, sentBytes - (_previousSentBytes ?? sentBytes));

        _previousReceivedBytes = receivedBytes;
        _previousSentBytes = sentBytes;
        _previousSampledAt = sampledAt;

        return new RealtimeTelemetrySnapshot(
            state,
            sampledAt,
            sampledAt - _connectedAt.Value,
            Math.Max(0, receivedBytes - _sessionInitialReceivedBytes.Value),
            Math.Max(0, sentBytes - _sessionInitialSentBytes.Value),
            downloadedDelta / elapsed,
            uploadedDelta / elapsed,
            true,
            adapter.Name);
    }

    private void ResetCounters()
    {
        _interfaceId = null;
        _previousSampledAt = null;
        _previousReceivedBytes = null;
        _previousSentBytes = null;
        _sessionInitialReceivedBytes = null;
        _sessionInitialSentBytes = null;
    }

    public static bool IsTunnelAdapterReady() =>
        FindTunnelAdapter()?.GetIPProperties().UnicastAddresses.Any(address =>
            address.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
            !System.Net.IPAddress.IsLoopback(address.Address)) == true;

    private static NetworkInterface? FindTunnelAdapter() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)
            .FirstOrDefault(adapter =>
                adapter.Name.Contains(TunnelAdapterName, StringComparison.OrdinalIgnoreCase) ||
                adapter.Description.Contains(TunnelAdapterName, StringComparison.OrdinalIgnoreCase));
}
