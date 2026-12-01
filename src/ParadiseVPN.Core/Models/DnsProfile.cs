namespace ParadiseVPN.Core.Models;

public enum DnsProfile
{
    Automatic = 0,
    Cloudflare = 1,
    Google = 2,
    AdGuard = 3,
    XboxDns = 4,
    Quad9 = 5
}

public static class DnsProfileExtensions
{
    public static string DisplayName(this DnsProfile profile) => profile switch
    {
        DnsProfile.Cloudflare => "Cloudflare (1.1.1.1)",
        DnsProfile.Google => "Google (8.8.8.8)",
        DnsProfile.AdGuard => "AdGuard (94.140.14.14)",
        DnsProfile.XboxDns => "Xbox DNS (xbox-dns.ru)",
        DnsProfile.Quad9 => "Quad9 (9.9.9.9)",
        _ => "Автоматически"
    };

    public static IReadOnlyList<string> TunServers(this DnsProfile profile) => profile switch
    {
        DnsProfile.Cloudflare => ["1.1.1.1", "1.0.0.1"],
        DnsProfile.Google => ["8.8.8.8", "8.8.4.4"],
        DnsProfile.AdGuard => ["94.140.14.14", "94.140.15.15"],
        DnsProfile.XboxDns => ["111.88.96.50", "111.88.96.51"],
        DnsProfile.Quad9 => ["9.9.9.9", "149.112.112.112"],
        _ => ["1.1.1.1", "1.0.0.1"]
    };

    public static IReadOnlyList<string> XrayServers(this DnsProfile profile) => profile switch
    {
        DnsProfile.Cloudflare => ["https://1.1.1.1/dns-query", "https://1.0.0.1/dns-query"],
        DnsProfile.Google => ["https://dns.google/dns-query"],
        DnsProfile.AdGuard => ["https://dns.adguard-dns.com/dns-query"],
        DnsProfile.XboxDns => ["https://xbox-dns.ru/dns-query"],
        DnsProfile.Quad9 => ["https://dns.quad9.net/dns-query"],
        _ => []
    };
}
