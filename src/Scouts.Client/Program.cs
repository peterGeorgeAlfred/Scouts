using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;
using MudBlazor.Services;
using Scouts.Client;
using Scouts.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? builder.HostEnvironment.BaseAddress;
// In Blazor WASM "Scoped" == one instance for the whole app session.
builder.Services.AddScoped<BrowserStorage>();
builder.Services.AddScoped<UiStateService>();
builder.Services.AddScoped<IStringLocalizer, JsonStringLocalizer>();
// Error handling (docs/ARCHITECTURE.md "Error handling"): every API call goes through ApiHttpHandler, which detects
// "server unreachable" (ServerStatus -> banner), timeouts and expired tokens (TokenRefresher).
// Timeout is infinite here on purpose: ApiHttpHandler applies its own, so a timeout is not confused with a cancel.
var apiBase = new Uri(apiBaseUrl);
builder.Services.AddScoped(sp => new ServerStatus(sp.GetRequiredService<Microsoft.JSInterop.IJSRuntime>(), apiBase));
builder.Services.AddScoped(sp => new TokenRefresher(sp.GetRequiredService<BrowserStorage>(), apiBase));
builder.Services.AddScoped<ApiHttpHandler>();
builder.Services.AddScoped(sp => new HttpClient(sp.GetRequiredService<ApiHttpHandler>()) { BaseAddress = apiBase, Timeout = Timeout.InfiniteTimeSpan });
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AuthenticationStateProvider, JwtAuthenticationStateProvider>();
builder.Services.AddAuthorizationCore();
builder.Services.AddMudServices();

var host = builder.Build();
// Load saved language/theme + culture BEFORE first render (no English flash, correct RTL from the start).
var ui = host.Services.GetRequiredService<UiStateService>();
await ui.InitializeAsync();
ApiErrors.Translate = ui.T; // friendly API error texts in the current language
// Room kept free for a hosting ad bar at the bottom (wwwroot/appsettings*.json Ui:BottomInsetPx; clamped so a typo can't hide the UI).
var bottomInset = Math.Clamp(builder.Configuration.GetValue("Ui:BottomInsetPx", 0), 0, 200);
if (bottomInset > 0) await host.Services.GetRequiredService<IJSRuntime>().InvokeVoidAsync("scouts.setBottomInset", bottomInset);
await host.RunAsync();
