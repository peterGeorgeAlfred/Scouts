using System.Net.Http.Json;
using Scouts.Shared;

namespace Scouts.Web.Client.Services;

/// <summary>
/// Renews the access token with the refresh token (POST identity/refresh). Identity bearer tokens expire after ~1 hour:
/// without this every page started failing an hour after sign-in.
///  - Used by ApiHttpHandler on any 401 (then the request is retried once) and therefore also by the auth state provider.
///  - Single flight: parallel 401s share ONE refresh call.
///  - Own HttpClient without handlers (the handler depends on this class: no recursion).
///  - Rejected (refresh token expired/revoked) -> SessionExpired is raised once; MainLayout signs out and opens login?expired=true.
///  - Unreachable (server down) -> nothing is cleared: the user stays signed in and the offline banner explains.
/// </summary>
public sealed class TokenRefresher(BrowserStorage storage, Uri apiBase, CircuitClient client)
{
    public enum Result { Refreshed, Rejected, Unreachable }

    private readonly HttpClient _http = new() { BaseAddress = apiBase, Timeout = TimeSpan.FromSeconds(30) };
    private Task<Result>? _running;
    private bool _expiredRaised;

    public event Action? SessionExpired;

    public async Task<Result> RefreshAsync()
    {
        if (_running is not null) return await _running;
        _running = RunAsync();
        try { return await _running; }
        finally { _running = null; }
    }

    /// <summary>Raise SessionExpired (once until the next sign-in).</summary>
    public void NotifySessionExpired()
    {
        if (_expiredRaised) return;
        _expiredRaised = true;
        SessionExpired?.Invoke();
    }

    /// <summary>Call after a successful sign-in.</summary>
    public void Reset() => _expiredRaised = false;

    private async Task<Result> RunAsync()
    {
        var refreshToken = await storage.GetAsync("refreshToken");
        if (string.IsNullOrWhiteSpace(refreshToken)) return Result.Rejected;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "identity/refresh") { Content = JsonContent.Create(new { refreshToken }) };
            Scouts.Web.Services.InternalCall.Stamp(request, client.Ip, client.UserAgent); // real IP in the action log
            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return (int)response.StatusCode >= 500 ? Result.Unreachable : Result.Rejected;
            var tokens = await response.Content.ReadFromJsonAsync<LoginResponse>();
            if (tokens is null) return Result.Rejected;
            await storage.SetAsync("accessToken", tokens.AccessToken);
            await storage.SetAsync("refreshToken", tokens.RefreshToken);
            return Result.Refreshed;
        }
        catch (Exception) { return Result.Unreachable; }
    }
}
