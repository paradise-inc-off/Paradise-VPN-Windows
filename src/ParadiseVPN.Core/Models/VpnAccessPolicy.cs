namespace ParadiseVPN.Core.Models;

public static class VpnAccessPolicy
{
    public static bool HasActivePlan(SubscriptionInfo? subscription, DateTimeOffset now) =>
        subscription is { IsActive: true, IsExpired: false } && (subscription.EndDate is null || subscription.EndDate > now);

    public static bool Allows(SubscriptionInfo? subscription, IReadOnlyCollection<DeviceInfo> devices, string hwid, DateTimeOffset now) =>
        HasActivePlan(subscription, now) && (subscription!.DeviceLimit <= 0 || devices.Count < subscription.DeviceLimit || devices.Any(device => SameDevice(device.Hwid, hwid)));

    public static bool SameDevice(string? left, string? right)
    {
        var first = Compact(left);
        var second = Compact(right);
        return first.Length > 0 && first.Equals(second, StringComparison.OrdinalIgnoreCase);
    }

    private static string Compact(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        return new string(value.Where(char.IsLetterOrDigit).ToArray());
    }
}
