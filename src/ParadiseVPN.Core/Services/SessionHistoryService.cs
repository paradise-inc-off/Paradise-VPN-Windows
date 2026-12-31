using System.Text.Json;
using ParadiseVPN.Core.Configuration;

namespace ParadiseVPN.Core.Services;

public sealed record SessionHistoryEntry(
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    string LocationName,
    long DownloadedBytes,
    long UploadedBytes)
{
    public TimeSpan Duration => EndedAt > StartedAt ? EndedAt - StartedAt : TimeSpan.Zero;
}

/// <summary>
/// Keeps a compact local history for the last 90 VPN sessions. The file contains
/// only aggregate bytes, duration and selected location; no destinations or DNS data.
/// </summary>
public sealed class SessionHistoryService
{
    private const int MaxEntries = 90;
    private readonly string _path;

    public SessionHistoryService(long accountId) =>
        _path = Path.Combine(AppOptions.DataDirectory, $"session-history-{accountId}.json");
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true };

    public IReadOnlyList<SessionHistoryEntry> Load()
    {
        try
        {
            if (!File.Exists(_path))
                return [];
            return JsonSerializer.Deserialize<List<SessionHistoryEntry>>(File.ReadAllText(_path), _json)
                ?.OrderByDescending(entry => entry.StartedAt)
                .Take(MaxEntries)
                .ToArray() ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void Append(SessionHistoryEntry entry)
    {
        try
        {
            Directory.CreateDirectory(AppOptions.DataDirectory);
            var entries = Load().Prepend(entry).Take(MaxEntries).ToArray();
            File.WriteAllText(_path, JsonSerializer.Serialize(entries, _json));
        }
        catch
        {
            // History must never affect connection state or the user's ability to disconnect.
        }
    }

    public static (TimeSpan Duration, long DownloadedBytes, long UploadedBytes) SummarizeWeek(
        IEnumerable<SessionHistoryEntry> entries,
        DateTimeOffset now)
    {
        var weekStart = now.AddDays(-7);
        var relevant = entries.Where(entry => entry.EndedAt >= weekStart).ToArray();
        return (
            TimeSpan.FromSeconds(relevant.Sum(entry => entry.Duration.TotalSeconds)),
            relevant.Sum(entry => entry.DownloadedBytes),
            relevant.Sum(entry => entry.UploadedBytes));
    }
}
