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

    public async Task<LocationQualitySnapshot> CheckAsync(
        VpnLocation location,
        CancellationToken cancellationToken = default)
    {
        var checkedAt = DateTimeOffset.UtcNow;
        if (location.IsAutomatic || string.IsNullOrWhiteSpace(location.Address) || location.Port is not > 0)
            return LocationQualitySnapshot.Unknown(location.Id, checkedAt);

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ConnectTimeout);
            using var client = new TcpClient();
            var stopwatch = Stopwatch.StartNew();
            await client.ConnectAsync(location.Address, location.Port.Value, timeout.Token);
            stopwatch.Stop();
            return new LocationQualitySnapshot(
                location.Id,
                Math.Max(1, (int)Math.Round(stopwatch.Elapsed.TotalMilliseconds)),
                true,
                checkedAt);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return new LocationQualitySnapshot(location.Id, null, false, checkedAt);
        }
    }
}
