// Scouts.Web = API + Blazor Server UI in ONE app (one publish, one site). Two halves:
//  1. API (Controllers/, /identity, /health): same as the old Scouts.Api. Bearer tokens, scope-based permissions,
//     ProblemDetails errors, audit trail + action log. Other clients (mobile, scripts) can still call it.
//  2. UI (Client/): the old WASM pages, now Interactive Server (prerender off: pages read localStorage via JS on start).
//     Pages call the API above over HTTP from the server (ApiClient), so every permission check stays in the controllers.
// See docs/ARCHITECTURE.md "Single-project host (Scouts.Web)".
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using MudBlazor.Services;
using Scouts.Web.Client.Services;
using Scouts.Web.Data;
using Scouts.Web.Services;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

// ================================ API ================================
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = IdentityConstants.BearerScheme;
    options.DefaultChallengeScheme = IdentityConstants.BearerScheme;
    options.DefaultScheme = IdentityConstants.BearerScheme;
}).AddBearerToken(IdentityConstants.BearerScheme);

// SuperAdmin-only endpoints (users & roles, audit trail, action log): DB-checked, see SuperAdminPolicy.cs.
builder.Services.AddAuthorization(options => options.AddPolicy(AppPolicies.SuperAdminOnly,
    policy => policy.RequireAuthenticatedUser().AddRequirements(new SuperAdminRequirement())));
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, SuperAdminHandler>();
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<AppDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders()
.AddApiEndpoints();

builder.Services.AddSingleton<IEmailSender<ApplicationUser>, DevelopmentEmailSender>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ScopeAccessService>();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<DatabaseSeeder>();
// Action log: middleware -> in-memory queue -> background writer (Services/Audit/ActionLogging.cs).
// The audit trail needs no registration: AppDbContext writes it on every save.
builder.Services.AddSingleton<Scouts.Web.Services.Audit.ActionLogQueue>();
builder.Services.AddHostedService<Scouts.Web.Services.Audit.ActionLogWriter>();
// Every API error leaves as ProblemDetails JSON (never an HTML page or a stack trace): see GlobalExceptionHandler.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers();
builder.Services.AddOpenApi();
// Only needed for OTHER front-ends on other origins; the Blazor UI is same-origin (and calls from the server anyway).
builder.Services.AddCors(options => options.AddPolicy("Client", policy =>
{
    var origins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

// ================================ UI (Blazor Server) ================================
// "Scoped" here = one instance per circuit (browser tab). Same services as the old WASM Program.cs, plus:
//   ApiBase (where the UI's HttpClient points), CircuitClient (browser IP/device), CultureCircuitHandler (per-user culture).
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddScoped(ApiBase.Create);
builder.Services.AddScoped<CircuitClient>();
builder.Services.AddScoped<CircuitHandler, CultureCircuitHandler>();
builder.Services.AddScoped<BrowserStorage>();
builder.Services.AddScoped<UiStateService>();
builder.Services.AddScoped<IStringLocalizer, JsonStringLocalizer>();
// Error handling (docs/ARCHITECTURE.md "Error handling"): every API call goes through ApiHttpHandler (timeouts, 503 ->
// ServerStatus banner, expired token -> TokenRefresher). Timeout infinite on purpose: ApiHttpHandler applies its own.
builder.Services.AddScoped(sp => new ServerStatus(sp.GetRequiredService<Microsoft.JSInterop.IJSRuntime>(), sp.GetRequiredService<ApiBase>().Uri));
builder.Services.AddScoped(sp => new TokenRefresher(sp.GetRequiredService<BrowserStorage>(), sp.GetRequiredService<ApiBase>().Uri, sp.GetRequiredService<CircuitClient>()));
builder.Services.AddScoped<ApiHttpHandler>();
builder.Services.AddScoped(sp => new HttpClient(sp.GetRequiredService<ApiHttpHandler>()) { BaseAddress = sp.GetRequiredService<ApiBase>().Uri, Timeout = Timeout.InfiniteTimeSpan });
builder.Services.AddScoped<ApiClient>();
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<ProfileService>();
builder.Services.AddScoped<AuthService>();
// Must come AFTER AddRazorComponents: replaces Blazor's default (cookie/HttpContext based) provider. Who is signed in
// comes from the bearer token in the browser's localStorage, checked with GET api/auth/me (as in WASM).
builder.Services.AddScoped<AuthenticationStateProvider, JwtAuthenticationStateProvider>();
builder.Services.AddMudServices();

var app = builder.Build();

// API-ish paths get JSON (ProblemDetails) for empty error responses; everything else is a UI page.
static bool IsApiPath(HttpContext c) =>
    c.Request.Path.StartsWithSegments("/api") || c.Request.Path.StartsWithSegments("/identity") || c.Request.Path.StartsWithSegments("/health")
    || c.Request.Path.StartsWithSegments("/openapi") || c.Request.Path.StartsWithSegments("/uploads");

app.UseMiddleware<InternalCallMiddleware>();                       // first: real browser IP for the UI's own API calls
app.UseMiddleware<Scouts.Web.Services.Audit.ActionLogMiddleware>(); // logs the status the client really receives
app.UseExceptionHandler();   // catches exceptions from everything below
app.UseWhen(IsApiPath, api => api.UseStatusCodePages());              // empty 4xx/5xx bodies (Forbid(), NotFound()) -> ProblemDetails
app.UseWhen(c => !IsApiPath(c), ui => ui.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true)); // unknown page -> 404 page
if (app.Environment.IsDevelopment()) app.MapOpenApi();
// Internal calls skip the redirect: following it would drop the bearer header (Api:InternalBaseUrl may be plain http).
app.UseWhen(c => !InternalCall.IsInternal(c), web => web.UseHttpsRedirection());
app.UseStaticFiles();        // wwwroot/uploads: files written at runtime (MapStaticAssets only knows build-time files)
app.UseRouting();            // explicit and AFTER the status-code pages, so a re-executed request (/not-found) is routed again
app.UseCors("Client");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();        // required by Razor components; API endpoints take JSON, so they are unaffected

app.MapStaticAssets();
app.MapGroup("/identity").MapIdentityApi<ApplicationUser>();
app.MapControllers();
// Used by the UI while it shows the "server unavailable" banner (ServerStatus): healthy only when the DB answers too,
// otherwise it would flip back to "online" while every real call still fails with 503.
app.MapGet("/health", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { status = "healthy", utc = DateTime.UtcNow })
        : Results.Problem(title: "The database is temporarily unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable));
// AllowAnonymous: pages carry [Authorize], but the page REQUEST has no bearer token (it lives in localStorage), so the
// server must not challenge it. Sign-in is enforced inside the circuit by AuthorizeRouteView (Client/Routes.razor),
// and every piece of data is protected by the API itself.
app.MapRazorComponents<Scouts.Web.Client.App>()
    .AddInteractiveServerRenderMode()
    .AllowAnonymous();

using (var scope = app.Services.CreateScope())
    await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync();

await app.RunAsync();

public partial class Program;
