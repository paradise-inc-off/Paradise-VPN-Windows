using System.Net;
using System.Text.Json;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Networking;
using ParadiseVPN.Core.Security;

static class SessionChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        await RefreshResponsesAsync(check);
        await FinishRefreshAfterCancellationAsync(check, logout: false);
        await FinishRefreshAfterCancellationAsync(check, logout: true);
    }

    private static async Task RefreshResponsesAsync(Action<bool, string> check)
    {
        var requests = 0;
        var active = "";
        var refreshStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = CreateClient(async request =>
        {
            var route = request.RequestUri!.AbsolutePath;
            if (route.EndsWith("/login")) return Json("""{"access_token":"initial","refresh_token":"keep-refresh"}""");
            if (route.EndsWith("/refresh"))
            {
                var wanted = requests < 4 ? "keep-refresh" : "rotated-refresh";
                using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
                if (request.Headers.Authorization?.Scheme != "Bearer" || request.Headers.Authorization.Parameter != wanted ||
                    payload.RootElement.GetProperty("refresh_token").GetString() != wanted)
                    throw new InvalidOperationException("Refresh token must appear in both header and body.");
                switch (++requests)
                {
                    case 1: return Json("""{"detail":"unavailable"}""", HttpStatusCode.ServiceUnavailable);
                    case 2: return Json("<html>Gateway denied</html>", HttpStatusCode.Forbidden);
                    case 3:
                        refreshStarted.SetResult();
                        await release.Task;
                        active = "access-only";
                        return Json("""{"data":{"access_token":"access-only"}}""");
                    case 4:
                        active = "rotated";
                        return Json("""{"access_token":"rotated","refresh_token":"rotated-refresh"}""");
                    default:
                        return Json("""{"detail":{"code":"refresh_token_revoked"}}""", HttpStatusCode.Unauthorized);
                }
            }
            return request.Headers.Authorization?.Parameter == active && route != "/cabinet/subscription"
                ? Json("""{"id":123}""") : Json("{}", HttpStatusCode.Unauthorized);
        });

        var store = new MemorySessionStore();
        var client = new CabinetApiClient(store, http);
        await client.LoginAsync("fixture@example.invalid", "test");
        await ExpectStatusAsync(client.GetMeAsync(), HttpStatusCode.ServiceUnavailable);
        await ExpectStatusAsync(client.GetMeAsync(), HttpStatusCode.Forbidden);
        check(client.HasStoredSession && store.Load()?.RefreshToken == "keep-refresh", "Temporary backend and gateway failures keep the session");

        var first = client.GetMeAsync();
        await refreshStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = client.GetMeAsync();
        release.SetResult();
        await Task.WhenAll(first, second);
        check(requests == 3 && first.Result.Id == 123 && second.Result.Id == 123 &&
            store.Load() == new StoredSession("access-only", "keep-refresh"),
            "Parallel requests share renewal and an access-only response retains the original refresh token");

        await ExpectStatusAsync(client.GetSubscriptionAsync(), HttpStatusCode.Unauthorized);
        check(client.HasStoredSession && store.Load()?.RefreshToken == "rotated-refresh",
            "A repeated 401 from a resource does not clear a refreshed session");
        var restarted = new CabinetApiClient(store, http);
        check((await restarted.GetMeAsync()).Id == 123 && requests == 4, "A new client restores the rotated session");
        active = "";
        await ExpectStatusAsync(restarted.GetMeAsync(), HttpStatusCode.Unauthorized);
        check(!restarted.HasStoredSession && store.Load() is null, "Explicit refresh revocation clears the stored session");
    }

    private static async Task FinishRefreshAfterCancellationAsync(Action<bool, string> check, bool logout)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var http = CreateClient(async request =>
        {
            var route = request.RequestUri!.AbsolutePath;
            if (route.EndsWith("/login")) return Json("""{"access_token":"before","refresh_token":"before-refresh"}""");
            if (route.EndsWith("/logout")) return Json("{}");
            if (route.EndsWith("/refresh"))
            {
                calls++;
                started.SetResult();
                await release.Task;
                return Json("""{"access_token":"after","refresh_token":"after-refresh"}""");
            }
            return request.Headers.Authorization?.Parameter == "after"
                ? Json("""{"id":123}""") : Json("{}", HttpStatusCode.Unauthorized);
        });
        var store = new MemorySessionStore();
        var client = new CabinetApiClient(store, http);
        await client.LoginAsync("fixture@example.invalid", "test");
        using var canceled = new CancellationTokenSource();
        var request = client.GetMeAsync(canceled.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (logout) await client.LogoutAsync();
        else canceled.Cancel();
        release.SetResult();
        try
        {
            await request;
            throw new InvalidOperationException("Superseded request continued after refresh.");
        }
        catch (OperationCanceledException) { }
        if (logout)
            check(!client.HasStoredSession && store.Load() is null, "A late refresh cannot restore a signed-out session");
        else
            check(store.Load()?.RefreshToken == "after-refresh" && (await client.GetMeAsync()).Id == 123 && calls == 1,
                "Canceling a request does not lose a rotated refresh token");
    }

    private static async Task ExpectStatusAsync(Task task, HttpStatusCode status)
    {
        try { await task; }
        catch (CabinetApiException error) when (error.StatusCode == status) { return; }
        throw new InvalidOperationException($"Expected HTTP {(int)status}.");
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body) };

    private static HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new(new Fixture(send)) { BaseAddress = new Uri("https://fixture.invalid/") };

    private sealed class Fixture(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => send(request);
    }

    private sealed class MemorySessionStore : ISessionStore
    {
        private StoredSession? _session;
        public StoredSession? Load() => _session;
        public void Save(StoredSession session) => _session = session;
        public void Clear() => _session = null;
    }
}
