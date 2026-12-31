using System.Text.Json;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Networking;
using ParadiseVPN.Core.Security;
using ParadiseVPN.Core.Vpn;

var passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    passed++;
    Console.WriteLine("PASS " + message);
}
await UpdateChecks.RunAsync(Check);
if (args.Contains("--updates-only", StringComparer.Ordinal))
{
    Console.WriteLine($"{passed} update checks passed.");
    return;
}
await SecurityChecks.RunAsync(Check);
await SessionChecks.RunAsync(Check);
await RoutingChecks.RunAsync(Check);
if (args.Contains("--portable", StringComparer.Ordinal))
{
    ProfilePreservationChecks.Run(Check);
    Console.WriteLine($"{passed} portable checks passed.");
    return;
}
var now = DateTimeOffset.UtcNow;
var plan = new SubscriptionInfo { IsActive = true, EndDate = now.AddDays(1), DeviceLimit = 2 };
DeviceInfo[] devices = [new() { Hwid = "existing" }, new() { Hwid = "second" }];
Check(!VpnAccessPolicy.Allows(null, [], "new", now), "No subscription blocks connection");
Check(!VpnAccessPolicy.Allows(plan with { IsActive = false }, [], "new", now), "Inactive plan blocks connection");
Check(!VpnAccessPolicy.Allows(plan with { IsExpired = true }, [], "new", now), "Expired flag blocks connection");
Check(!VpnAccessPolicy.Allows(plan with { EndDate = now }, [], "new", now), "Expiry timestamp overrides active flag");
Check(!VpnAccessPolicy.Allows(plan, devices, "new", now), "Full device limit blocks new device");
Check(VpnAccessPolicy.Allows(plan, devices, "existing", now), "Already registered device can reconnect at full limit");
Check(VpnAccessPolicy.Allows(plan, [], "new", now), "Free device slot permits connection");
Check(!VpnAccessPolicy.Allows(plan, [], "new", now.AddDays(2)), "Running session loses access after expiry");
var reduction = JsonSerializer.Deserialize<DeviceReductionInfo>("""{"can_reduce":true,"min_device_limit":1,"current_device_limit":5}""")!;
Check(reduction.CanReduce && reduction.MinDeviceLimit == 1, "Android reduction response parses boolean");
var options = JsonSerializer.Deserialize<PurchaseOptions>("""{"tariffs":[{"id":7,"name":"Test","periods":[{"days":30,"price_kopeks":10000}]}]}""")!;
Check(options.Tariffs[0].Periods[0].PriceKopeks == 10000, "Purchase tariff response parses Android schema");
var flag = new VpnLocation("ro", "Romania [gemini]", "RO", "server");
Check(flag.FlagAsset.EndsWith("RO.svg"), "Romania uses local SVG flag");
var nodes = new SubscriptionClient(new HwidProvider(), new HttpClient(new NodeResponse()));
var parsed = await nodes.GetNodesAsync(new Uri("https://example.test/subscription"));
Check(parsed.Single().CountryCode == "RO", "Romania country recognized from subscription name");
var locations = new XrayConfigBuilder().ParseLocations("""{"outbounds":[{"tag":"Romania [gemini]","protocol":"vless","settings":{"vnext":[{"address":"example.test","port":443,"users":[{"id":"abc"}]}]}}]}""");
Check(locations.Any(l => l.CountryCode == "RO"), "Romania recognized from Xray tag");
var blockedClient = new SubscriptionClient(new HwidProvider(), new HttpClient(new BlockedResponse()));
try
{
    await blockedClient.GetXrayJsonAsync(new Uri("https://example.test/blocked"));
    throw new InvalidOperationException("Server device-limit header was ignored");
}
catch (SubscriptionClient.DeviceLimitException) { Check(true, "Server device-limit header prevents configuration loading"); }
ProfilePreservationChecks.Run(Check);
await XrayShutdownChecks.Run(Check);
Console.WriteLine($"{passed} checks passed.");

sealed class NodeResponse : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        { Content = new StringContent("vless://00000000-0000-0000-0000-000000000001@example.test:443?security=reality#Romania%20%5Bgemini%5D") });
}

sealed class BlockedResponse : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("blocked") };
        response.Headers.Add("x-hwid-max-devices-reached", "true");
        return Task.FromResult(response);
    }
}
