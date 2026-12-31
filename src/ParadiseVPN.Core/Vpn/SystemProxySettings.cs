using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ParadiseVPN.Core.Vpn;

public static class SystemProxySettings
{
    private const string SettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private const string BackupKey = @"Software\ParadiseVPN";
    private const int SettingsChanged = 39;
    private const int Refresh = 37;

    public static void Enable(string endpoint)
    {
        using var settings = Registry.CurrentUser.CreateSubKey(SettingsKey);
        using var backup = Registry.CurrentUser.CreateSubKey(BackupKey);
        if (backup.GetValue("ProxyWasActive") is not int active || active == 0)
        {
            backup.SetValue("SavedProxyEnable", settings.GetValue("ProxyEnable") ?? 0);
            backup.SetValue("SavedProxyServer", settings.GetValue("ProxyServer") as string ?? "");
            backup.SetValue("SavedProxyOverride", settings.GetValue("ProxyOverride") as string ?? "");
            backup.SetValue("ProxyWasActive", 1);
        }

        settings.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
        settings.SetValue("ProxyServer", endpoint, RegistryValueKind.String);
        settings.SetValue("ProxyOverride", "<local>;localhost;127.*;10.*;192.168.*;172.16.*;172.17.*;172.18.*;172.19.*;172.20.*;172.21.*;172.22.*;172.23.*;172.24.*;172.25.*;172.26.*;172.27.*;172.28.*;172.29.*;172.30.*;172.31.*", RegistryValueKind.String);
        backup.SetValue("OwnedProxyServer", endpoint);
        backup.SetValue("OwnedProxyOverride", settings.GetValue("ProxyOverride") as string ?? "");
        Notify();
    }

    public static bool IsActive(string endpoint)
    {
        using var settings = Registry.CurrentUser.OpenSubKey(SettingsKey);
        return settings?.GetValue("ProxyEnable") is 1 &&
            string.Equals(settings.GetValue("ProxyServer") as string, endpoint, StringComparison.OrdinalIgnoreCase);
    }

    public static void Restore()
    {
        using var backup = Registry.CurrentUser.OpenSubKey(BackupKey, writable: true);
        if (backup?.GetValue("ProxyWasActive") is not int active || active == 0)
            return;

        using var settings = Registry.CurrentUser.CreateSubKey(SettingsKey);
        // Preserve changes made by the user or another proxy client after us.
        var ownedServer = backup.GetValue("OwnedProxyServer") as string;
        var ownedOverride = backup.GetValue("OwnedProxyOverride") as string;
        if (ownedServer is null || settings.GetValue("ProxyEnable") is not int enabled || enabled != 1 ||
            !string.Equals(settings.GetValue("ProxyServer") as string, ownedServer, StringComparison.Ordinal) ||
            !string.Equals(settings.GetValue("ProxyOverride") as string, ownedOverride, StringComparison.Ordinal))
        {
            backup.SetValue("ProxyWasActive", 0, RegistryValueKind.DWord);
            return;
        }
        settings.SetValue("ProxyEnable", backup.GetValue("SavedProxyEnable") ?? 0, RegistryValueKind.DWord);
        settings.SetValue("ProxyServer", backup.GetValue("SavedProxyServer") as string ?? "", RegistryValueKind.String);
        settings.SetValue("ProxyOverride", backup.GetValue("SavedProxyOverride") as string ?? "", RegistryValueKind.String);
        backup.SetValue("ProxyWasActive", 0, RegistryValueKind.DWord);
        Notify();
    }

    private static void Notify()
    {
        InternetSetOption(IntPtr.Zero, SettingsChanged, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, Refresh, IntPtr.Zero, 0);
    }

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
}
