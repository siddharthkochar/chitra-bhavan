namespace Chitra.Sources;

/// <summary>
/// Gives up on a connection that does not open within a few seconds and tries a new one. Some connections to
/// wallhalla.com stall while opening, and the next one usually works.
/// </summary>
public sealed class RetryHandler() : DelegatingHandler(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) })
{
    private const int MaximumAttempts = 5;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await base.SendAsync(request, token);
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException
                && attempt < MaximumAttempts && request.Method == HttpMethod.Get && !token.IsCancellationRequested)
            {
                // A phone allows the network a moment after the app opens, so wait a little longer each time.
                await Task.Delay(TimeSpan.FromMilliseconds(300 * attempt), token);
            }
        }
    }
}
