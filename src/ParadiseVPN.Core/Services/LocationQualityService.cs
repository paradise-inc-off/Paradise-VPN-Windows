using System.Diagnostics;
using System.Net.Sockets;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.Core.Services;

public sealed record LocationQualitySnapshot(
    string LocationId,
    int? LatencyMs,
    bool IsReachable,
    DateTimeOffset CheckedAt)
{
    public static LocationQualitySnapshot Unknown(string locationId, DateTimeOffset checkedAt) =>
        new(locationId, null, false, checkedAt);
}

/// <summary>
/// Performs a bounded TCP handshake check to a VPN node. The result represents
/// reachability from the device, not the performance of encrypted user traffic.
/// </summary>
public sealed class LocationQualityService
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(2.5);

    private readonly SemaphoreSlim _connections = new(64);

    public static bool CanCheck(VpnLocation location) => !location.IsAutomatic &&
        (location.ProbeEndpoints.Count > 0 || HasSingleEndpoint(location));

    private static bool HasSingleEndpoint(VpnLocation location) =>
        !string.IsNullOrWhiteSpace(location.Address) && location.Port is > 0 and <= 65535;

    public async Task<LocationQualitySnapshot> CheckAsync(
        VpnLocation location,
        CancellationToken cancellationToken = default)
    {
        var checkedAt = DateTimeOffset.UtcNow;
        if (!CanCheck(location))
            return LocationQualitySnapshot.Unknown(location.Id, checkedAt);

        var endpoints = location.ProbeEndpoints.Count > 0
            ? location.ProbeEndpoints
            : [new VpnProbeEndpoint(location.Address!, location.Port!.Value)];

        var results = await Task.WhenAll(endpoints.Select(async endpoint =>
            (endpoint.IsFallback, Latency: await MeasureAsync(endpoint, cancellationToken))));
        var latency = results.Where(result => !result.IsFallback).Select(result => result.Latency).Min()
            ?? results.Where(result => result.IsFallback).Select(result => result.Latency).Min();

        return new LocationQualitySnapshot(location.Id, latency, latency.HasValue, checkedAt);
    }

    private async Task<int?> MeasureAsync(VpnProbeEndpoint endpoint, CancellationToken cancellationToken)
    {
        await _connections.WaitAsync(cancellationToken);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ConnectTimeout);
            using var client = new TcpClient();
            var stopwatch = Stopwatch.StartNew();
            await client.ConnectAsync(endpoint.Address, endpoint.Port, timeout.Token);
            return Math.Max(1, (int)Math.Round(stopwatch.Elapsed.TotalMilliseconds));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ArgumentException)
        {
            return null;
        }
        finally
        {
            _connections.Release();
        }
    }
}
