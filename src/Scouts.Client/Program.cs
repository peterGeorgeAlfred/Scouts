using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Localization;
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
builder.Services.AddScoped<AuthHeaderHandler>();
builder.Services.AddScoped(sp => new HttpClient(sp.GetRequiredService<AuthHeaderHandler>()) { BaseAddress = new Uri(apiBaseUrl) });
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AuthenticationStateProvider, JwtAuthenticationStateProvider>();
builder.Services.AddAuthorizationCore();
builder.Services.AddMudServices();

var host = builder.Build();
// Load saved language/theme + culture BEFORE first render (no English flash, correct RTL from the start).
await host.Services.GetRequiredService<UiStateService>().InitializeAsync();
await host.RunAsync();
