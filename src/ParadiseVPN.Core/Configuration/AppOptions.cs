namespace ParadiseVPN.Core.Configuration;

public static class AppOptions
{
    public static readonly Uri CabinetBaseUri = new("https://cabinet.paradisevpn.su/api/");
    public const string ProductName = "Paradise VPN";
    public static string Version { get; } = GetProductVersion();
    public static string UserAgent => $"ParadiseVPN/{Version} (Windows {Environment.OSVersion.Version.Build}; Xray)";

    public static string DataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParadiseVPN");

    public static string LogDirectory => Path.Combine(DataDirectory, "logs");

    private static string GetProductVersion()
    {
        var assemblyVersion = typeof(AppOptions).Assembly.GetName().Version;
        return assemblyVersion is null
            ? "0.3.1"
            : $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}";
    }
}
