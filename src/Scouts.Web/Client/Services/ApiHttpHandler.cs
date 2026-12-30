using System.Net;
using System.Net.Http.Headers;

namespace Scouts.Web.Client.Services;

/// <summary>
/// The ONE HTTP pipeline step every API call goes through (the app's HttpClient is built on it in Program.cs).
///  1. Adds the bearer token.
///  2. Timeout: 30s (2 min for uploads). HttpClient.Timeout is infinite on purpose, so a timeout can be told apart
///     from a caller cancelling.
///  3. Server unreachable / no internet / timeout -> ServerStatus.ReportOfflineAsync + throws ServerUnavailableException.
///     502/503/504 also mark the server offline. Any other response marks it online again.
///  4. 401 on an API call -> refresh the token once (TokenRefresher) and resend. If the refresh is rejected the session
///     is over -> TokenRefresher.NotifySessionExpired. Uploads (stream content) are not resent: the stream is used up.
/// Pages still see normal HttpResponseMessages / exceptions; friendly text comes from ApiErrors (translated).
/// </summary>
public sealed class ApiHttpHandler(BrowserStorage storage, TokenRefresher refresher, ServerStatus status, CircuitClient client) : DelegatingHandler(new HttpClientHandler())
{
    private static readonly TimeSpan NormalTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UploadTimeout = TimeSpan.FromMinutes(2);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Blazor Server: this runs ON THE SERVER. Forward the browser's IP + device so the action log is right (Services/InternalCall.cs).
        Scouts.Web.Services.InternalCall.Stamp(request, client.Ip, client.UserAgent);
        var token = await storage.GetAsync("accessToken");
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await SendGuardedAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized || string.IsNullOrWhiteSpace(token) || IsIdentityCall(request)) return response;

        switch (await refresher.RefreshAsync())
        {
            case TokenRefresher.Result.Refreshed when CanResend(request):
                response.Dispose();
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await storage.GetAsync("accessToken"));
                return await SendGuardedAsync(request, cancellationToken);
            case TokenRefresher.Result.Rejected:
                refresher.NotifySessionExpired();
                break;
        }
        return response;
    }

    private async Task<HttpResponseMessage> SendGuardedAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(request.Content is MultipartContent ? UploadTimeout : NormalTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        HttpResponseMessage response;
        try
        {
            response = await base.SendAsync(request, linked.Token);
        }
        catch (OperationCanceledException ex) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            await status.ReportOfflineAsync();
            throw new ServerUnavailableException(timedOut: true, ex);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is null)
        {
            // No HTTP status at all: the API could not be reached from the server (wrong Api:InternalBaseUrl, TLS, app stopping).
            await status.ReportOfflineAsync();
            throw new ServerUnavailableException(timedOut: false, ex);
        }

        if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout)
            await status.ReportOfflineAsync();
        else
            status.ReportOnline();
        return response;
    }

    // identity/login and identity/refresh answer 401 for wrong credentials / dead refresh tokens: never refresh on those.
    private static bool IsIdentityCall(HttpRequestMessage request) =>
        request.RequestUri?.AbsolutePath.StartsWith("/identity/", StringComparison.OrdinalIgnoreCase) == true;

    // JSON/string bodies can be sent again; streams (file uploads) are already consumed.
    private static bool CanResend(HttpRequestMessage request) => request.Content is null or not (StreamContent or MultipartContent);
}
