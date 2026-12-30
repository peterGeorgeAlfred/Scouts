using Microsoft.JSInterop;

namespace Scouts.Web.Client.Services;

/// <summary>Thrown by ApiHttpHandler when the API cannot be reached at all (server down, no internet, CORS/network failure, timeout).
/// It IS an HttpRequestException, so existing `catch (HttpRequestException)` blocks still work. ApiErrors.Describe turns it into friendly text.</summary>
public sealed class ServerUnavailableException(bool timedOut, Exception? inner = null)
    : HttpRequestException(timedOut ? "The server did not respond in time." : "The server could not be reached.", inner)
{
    public bool TimedOut { get; } = timedOut;
}

/// <summary>
/// Is the API (and its database) reachable? One instance per circuit. In Blazor Server a stopped server drops the whole
/// circuit (Blazor's own reconnect dialog shows); this banner mainly covers "database down" (503) and slow responses.
///  - ApiHttpHandler calls ReportOffline on network errors / timeouts / 502-504, and ReportOnline on any other response.
///  - While offline it pings GET /health (3s, 5s, 10s, then every 15s) with its own HttpClient (no handlers = no recursion)
///    and flips back to online by itself; "Retry now" calls CheckNowAsync.
///  - NoInternet tells "your device is offline" apart from "our server is down" (navigator.onLine) for a precise message.
/// UI: ServerStatusBanner (both layouts) shows the banner + "Connection restored"; MainLayout reloads what failed on Restored.
/// </summary>
public sealed class ServerStatus(IJSRuntime js, Uri apiBase)
{
    private static readonly int[] ProbeDelaysSeconds = [3, 5, 10, 15];
    private readonly HttpClient _probe = new() { BaseAddress = apiBase, Timeout = TimeSpan.FromSeconds(10) };
    private CancellationTokenSource? _probing;

    public bool IsOffline { get; private set; }
    public bool NoInternet { get; private set; }

    /// <summary>Offline state or reason changed. Subscribers must call InvokeAsync(StateHasChanged).</summary>
    public event Action? Changed;
    /// <summary>Raised once when the API answers again after being offline.</summary>
    public event Action? Restored;

    public async Task ReportOfflineAsync()
    {
        NoInternet = !await IsBrowserOnlineAsync();
        var wasOffline = IsOffline;
        IsOffline = true;
        Changed?.Invoke();
        if (!wasOffline) StartProbing();
    }

    public void ReportOnline()
    {
        if (!IsOffline) return;
        IsOffline = false;
        NoInternet = false;
        _probing?.Cancel();
        Changed?.Invoke();
        Restored?.Invoke();
    }

    /// <summary>Ping the API now ("Retry now" button). Returns true when it is back.</summary>
    public async Task<bool> CheckNowAsync()
    {
        try
        {
            using var response = await _probe.GetAsync("health");
            if (response.IsSuccessStatusCode) { ReportOnline(); return true; }
        }
        catch (Exception) { /* still down */ }
        NoInternet = !await IsBrowserOnlineAsync();
        Changed?.Invoke();
        return false;
    }

    private void StartProbing()
    {
        _probing?.Cancel();
        _probing = new CancellationTokenSource();
        _ = ProbeLoopAsync(_probing.Token); // fire and forget: every exception is handled inside
    }

    private async Task ProbeLoopAsync(CancellationToken ct)
    {
        for (var attempt = 0; !ct.IsCancellationRequested; attempt++)
        {
            try { await Task.Delay(TimeSpan.FromSeconds(ProbeDelaysSeconds[Math.Min(attempt, ProbeDelaysSeconds.Length - 1)]), ct); }
            catch (OperationCanceledException) { return; }
            if (await CheckNowAsync()) return;
        }
    }

    private async Task<bool> IsBrowserOnlineAsync()
    {
        try { return await js.InvokeAsync<bool>("scouts.isOnline"); }
        catch (Exception) { return true; } // unknown: assume the server is the problem
    }
}
