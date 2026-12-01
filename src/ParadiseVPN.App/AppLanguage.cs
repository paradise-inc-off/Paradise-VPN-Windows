using System.Globalization;
using Microsoft.Win32;
using AppLanguages = Microsoft.Windows.Globalization.ApplicationLanguages;

namespace ParadiseVPN.App;

internal static class AppLanguage
{
    private const string RegistryPath = @"Software\ParadiseVPN";
    private const string RegistryValue = "Language";

    public static string CurrentTag { get; private set; } = "ru-RU";
    public static bool IsEnglish => CurrentTag.StartsWith("en", StringComparison.OrdinalIgnoreCase);

    public static void ApplySaved()
    {
        var saved = ReadSaved();
        // Do not mutate the WinRT resource context while the WinUI Application is
        // being constructed. The override is persisted by Windows when the user
        // changes it, so startup only needs to restore the matching .NET culture.
        ApplyCulture(saved is "en-US" ? saved : "ru-RU");
    }

    public static bool Set(string? languageTag)
    {
        var normalized = languageTag == "en-US" ? "en-US" : "ru-RU";
        if (string.Equals(CurrentTag, normalized, StringComparison.Ordinal))
            return false;

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath, true);
            key.SetValue(RegistryValue, normalized, RegistryValueKind.String);
        }
        catch
        {
        }

        try
        {
            // Apply this only in response to a user action, after WinUI is ready.
            // Windows persists the override for the next process start.
            AppLanguages.PrimaryLanguageOverride = normalized;
        }
        catch (Exception exception)
        {
            // Dynamic text can still use the selected culture even if the
            // resource manager is unavailable in an unpackaged environment.
            StartupDiagnostics.Write("Language resource override was not applied.", exception);
        }

        ApplyCulture(normalized);
        return true;
    }

    public static string Text(string russian, string english) => IsEnglish ? english : russian;

    private static void ApplyCulture(string languageTag)
    {
        CurrentTag = languageTag;
        var culture = CultureInfo.GetCultureInfo(languageTag);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
    }

    private static string? ReadSaved()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath);
            return key?.GetValue(RegistryValue) as string;
        }
        catch
        {
            return null;
        }
    }
}
