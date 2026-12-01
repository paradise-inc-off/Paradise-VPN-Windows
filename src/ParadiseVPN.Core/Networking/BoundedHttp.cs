namespace ParadiseVPN.Core.Networking;

internal static class BoundedHttp
{
    public static HttpClient Create(TimeSpan timeout, Uri? baseAddress = null) =>
        new(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = baseAddress,
            Timeout = timeout
        };

    public static async Task<string> ReadAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(25));
        await content.LoadIntoBufferAsync(maxBytes, deadline.Token);
        return await content.ReadAsStringAsync(deadline.Token);
    }
}
