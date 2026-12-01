using Microsoft.Win32;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Services;

namespace ParadiseVPN.App.Services;

internal static class AccountAlerts
{
    private const string RegistryPath = @"Software\ParadiseVPN";
    private const string BalanceValue = "NotifyBalanceKopeks";
    private const string SubscriptionValue = "NotifySubscriptionState";
    private const string ExpiredTicksValue = "NotifyExpiredTicks";
    private const string DevicesValue = "NotifyDevices";

    public static void Publish(AccountSnapshot snapshot, Action<string, bool> inApp)
    {
        PublishBalance(snapshot.Balance, inApp);
        PublishDevices(snapshot.Devices, snapshot.Subscription?.DeviceLimit ?? 0, inApp);
        PublishSubscription(snapshot.Subscription, inApp);
    }

    public static void SlotsPurchased(int added, int newLimit)
    {
        if (added <= 0 || newLimit <= 0)
            return;

        var title = added == 1
            ? Text("Добавлен +1 слот устройства", "+1 device slot added")
            : Text($"Добавлено +{added} слотов устройств", $"+{added} device slots added");
        var body = Text(
            $"Лимит устройств увеличен. Теперь доступно до {newLimit} устройств одновременно.",
            $"Device limit increased. You can now use up to {newLimit} devices simultaneously.");
        DesktopNotifications.Show(title, body);
    }

    private static void PublishBalance(BalanceInfo balance, Action<string, bool> inApp)
    {
        var previous = ReadString(BalanceValue);
        WriteString(BalanceValue, balance.BalanceKopeks.ToString());
        if (previous is null || !long.TryParse(previous, out var previousKopeks) || balance.BalanceKopeks <= previousKopeks)
            return;

        var added = (balance.BalanceKopeks - previousKopeks) / 100m;
        var title = Text($"Баланс пополнен на {added:0.##} ₽", $"Balance topped up by {added:0.##} ₽");
        var body = Text($"Текущий баланс: {balance.BalanceRubles:0.##} ₽.", $"Current balance: {balance.BalanceRubles:0.##} ₽.");
        DesktopNotifications.Show(title, body);
        inApp($"{title}. {body}", false);
    }

    private static void PublishSubscription(SubscriptionInfo? subscription, Action<string, bool> inApp)
    {
        if (subscription is null)
        {
            WriteString(SubscriptionValue, "none");
            return;
        }

        var days = DaysRemaining(subscription);
        var name = string.IsNullOrWhiteSpace(subscription.TariffName)
            ? Text("Подписка", "Subscription")
            : subscription.TariffName.Trim();
        var expired = subscription.IsExpired || (!subscription.IsActive && days <= 0);
        if (expired)
        {
            var now = DateTimeOffset.UtcNow.Ticks;
            var last = ReadLong(ExpiredTicksValue);
            WriteString(SubscriptionValue, "expired");
            if (last > 0 && now - last < TimeSpan.FromHours(24).Ticks)
                return;

            WriteLong(ExpiredTicksValue, now);
            var title = Text("Срок действия подписки истёк", "Your subscription has expired");
            var body = Text($"Тариф «{name}» завершён. Откройте приложение, чтобы продлить доступ.", $"Plan \"{name}\" has ended. Open the app to renew access.");
            DesktopNotifications.Show(title, body);
            inApp(body, true);
            return;
        }

        if (subscription.IsTrial && days is >= 1 and <= 3)
        {
            NotifyOnce($"trial:{days}",
                Text("Пробный период завершается", "Trial period is ending"),
                Text($"Осталось {days} дн. бесплатного доступа. Оформите подписку, чтобы VPN не отключился.", $"{days} days of free access remain. Subscribe so the VPN stays connected."),
                inApp,
                error: false);
            return;
        }

        if (!subscription.IsTrial && days is >= 1 and <= 7)
        {
            var title = days == 1
                ? Text("Подписка заканчивается завтра", "Subscription expires tomorrow")
                : Text($"Подписка заканчивается через {days} дн.", $"Subscription expires in {days} days");
            var body = Text($"Тариф «{name}» скоро завершится. Продлите подписку, чтобы не потерять доступ к VPN.", $"Plan \"{name}\" is ending soon. Renew it to keep VPN access.");
            NotifyOnce($"expiring:{days}", title, body, inApp, error: false);
            return;
        }

        WriteString(SubscriptionValue, "ok");
        WriteLong(ExpiredTicksValue, 0);
    }

    private static void PublishDevices(IReadOnlyList<DeviceInfo> devices, int deviceLimit, Action<string, bool> inApp)
    {
        var current = devices
            .Where(device => !string.IsNullOrWhiteSpace(device.Hwid))
            .GroupBy(device => device.Hwid, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().DisplayName, StringComparer.Ordinal);
        var stored = ReadString(DevicesValue);
        WriteString(DevicesValue, string.Join('\n', current.Select(pair => $"{pair.Key}\t{pair.Value.Replace('\n', ' ')}")));
        if (stored is null)
            return;

        var previous = stored.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', 2))
            .Where(parts => parts.Length > 0 && parts[0].Length > 0)
            .GroupBy(parts => parts[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Length > 1 ? group.First()[1] : group.Key, StringComparer.Ordinal);
        var limit = deviceLimit > 0 ? deviceLimit : Math.Max(current.Count, 1);

        foreach (var added in current.Where(pair => !previous.ContainsKey(pair.Key)))
        {
            var title = Text("Новое устройство подключено", "New device connected");
            var body = Text($"К подписке подключено «{added.Value}» ({current.Count} из {limit}).", $"\"{added.Value}\" connected to your subscription ({current.Count} of {limit}).");
            DesktopNotifications.Show(title, body);
            inApp(body, false);
        }

        foreach (var removed in previous.Where(pair => !current.ContainsKey(pair.Key)))
        {
            var title = Text("Устройство отключено", "Device disconnected");
            var body = Text($"Устройство «{removed.Value}» отключено от подписки ({current.Count} из {limit}).", $"\"{removed.Value}\" was disconnected ({current.Count} of {limit}).");
            DesktopNotifications.Show(title, body);
            inApp(body, false);
        }
    }

    private static void NotifyOnce(string key, string title, string body, Action<string, bool> inApp, bool error)
    {
        if (string.Equals(ReadString(SubscriptionValue), key, StringComparison.Ordinal))
            return;

        WriteString(SubscriptionValue, key);
        DesktopNotifications.Show(title, body);
        inApp(body, error);
    }

    private static int DaysRemaining(SubscriptionInfo subscription)
    {
        if (subscription.DaysLeft > 0)
            return subscription.DaysLeft;
        if (subscription.EndDate is not { } end)
            return 0;

        var days = (end - DateTimeOffset.Now).TotalDays;
        return days <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(days));
    }

    private static string Text(string russian, string english) => AppLanguage.Text(russian, english);

    private static string? ReadString(string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return key?.GetValue(name)?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static long ReadLong(string name)
    {
        var text = ReadString(name);
        return long.TryParse(text, out var value) ? value : 0;
    }

    private static void WriteString(string name, string value)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath, true);
            key?.SetValue(name, value, RegistryValueKind.String);
        }
        catch
        {
        }
    }

    private static void WriteLong(string name, long value) => WriteString(name, value.ToString());
}
