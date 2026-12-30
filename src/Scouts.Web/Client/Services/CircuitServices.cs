using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Scouts.Web.Client.Services;

// BLAZOR SERVER NOTES (the UI used to be WebAssembly):
//  - "Scoped" = one instance per CIRCUIT (= one browser tab), no longer one per app. Never keep per-user state in statics.
//  - Pages still call the API over HTTP (ApiClient -> this same app's /api) so permission checks stay in ONE place:
//    the controllers + ScopeAccessService. The calls go server -> server; ApiBase says where to.

/// <summary>Base address the UI uses for its API calls. Default: the address the browser opened (NavigationManager.BaseUri).
/// Set Api:InternalBaseUrl when the server cannot reach its own public URL (reverse proxy, hairpin NAT, internal TLS),
/// e.g. "http://localhost:5000/". Uploaded file links never use it (ApiClient.FileUrl is relative).</summary>
public sealed record ApiBase(Uri Uri)
{
    public static ApiBase Create(IServiceProvider sp)
    {
        var configured = sp.GetRequiredService<IConfiguration>()["Api:InternalBaseUrl"];
        var url = string.IsNullOrWhiteSpace(configured) ? sp.GetRequiredService<NavigationManager>().BaseUri : configured;
        return new ApiBase(new Uri(url.EndsWith('/') ? url : url + "/"));
    }
}

/// <summary>The browser behind this circuit (IP + User-Agent), captured from the page request in App.razor and passed to
/// Routes.razor (component parameters are data-protected, the browser cannot change them). Forwarded on every API call
/// (Services/InternalCall.cs) so the action log shows the user's real IP and device, not the server's.</summary>
public sealed class CircuitClient
{
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
}

/// <summary>
/// Per-user language on the server. CultureInfo.CurrentCulture flows with the async context, so setting it once (as WASM did
/// with DefaultThreadCurrentCulture) would either leak to other users or get lost. This handler wraps EVERY inbound
/// circuit activity (clicks, JS interop results, navigation) and applies this user's culture first: dates, numbers,
/// MudBlazor pickers and ApiErrors texts then follow the user's language.
/// </summary>
public sealed class CultureCircuitHandler(UiStateService ui) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        context =>
        {
            ui.ApplyCurrentCulture();
            return next(context);
        };
}
