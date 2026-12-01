using Microsoft.Win32;

namespace ParadiseVPN.Core.Security;

public sealed class HwidProvider
{
    private const string RegistryPath = @"Software\ParadiseVPN";
    private const string ValueName = "DeviceId";
    private string? _cached;

    public string GetOrCreate()
    {
        if (_cached is not null)
            return _cached;

        using var key = Registry.CurrentUser.CreateSubKey(RegistryPath, writable: true);
        var existing = key.GetValue(ValueName) as string;
        if (IsUuid(existing))
            return _cached = existing!;

        var generated = Guid.NewGuid().ToString();
        key.SetValue(ValueName, generated, RegistryValueKind.String);
        return _cached = generated;
    }

    private static bool IsUuid(string? value) => Guid.TryParse(value, out _);
}

