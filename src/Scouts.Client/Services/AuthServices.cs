using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Scouts.Shared;

namespace Scouts.Client.Services;

public sealed class AuthHeaderHandler(BrowserStorage storage) : DelegatingHandler(new HttpClientHandler())
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await storage.GetAsync("accessToken");
        if (!string.IsNullOrWhiteSpace(token)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await base.SendAsync(request, cancellationToken);
    }
}

public sealed class AuthService(HttpClient http, BrowserStorage storage, AuthenticationStateProvider stateProvider, PermissionService perms, ProfileService profile)
{
    public async Task<(bool Success, string? Error)> LoginAsync(string email, string password)
    {
        var response = await http.PostAsJsonAsync("identity/login?useCookies=false", new LoginRequest(email, password));
        if (!response.IsSuccessStatusCode) return (false, "Invalid email or password.");
        var tokens = await response.Content.ReadFromJsonAsync<LoginResponse>();
        if (tokens is null) return (false, "The authentication response was empty.");
        await storage.SetAsync("accessToken", tokens.AccessToken); await storage.SetAsync("refreshToken", tokens.RefreshToken); perms.Reset(); profile.Reset();
        ((JwtAuthenticationStateProvider)stateProvider).NotifyChanged(); return (true, null);
    }
    public async Task LogoutAsync()
    {
        perms.Reset(); profile.Reset(); await storage.RemoveAsync("accessToken"); await storage.RemoveAsync("refreshToken"); ((JwtAuthenticationStateProvider)stateProvider).NotifyChanged();
    }
}

public sealed class JwtAuthenticationStateProvider(BrowserStorage storage, HttpClient http) : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await storage.GetAsync("accessToken");
        if (string.IsNullOrWhiteSpace(token)) return Anonymous;
        try
        {
            var user = await http.GetFromJsonAsync<CurrentUserDto>("api/auth/me");
            if (user is null) return Anonymous;
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.DisplayName), new(ClaimTypes.Email, user.Email)
            };
            claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "IdentityBearer")));
        }
        catch (HttpRequestException)
        {
            if (await TryRefreshAsync())
            {
                try
                {
                    var user = await http.GetFromJsonAsync<CurrentUserDto>("api/auth/me");
                    if (user is not null)
                    {
                        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.DisplayName), new(ClaimTypes.Email, user.Email) };
                        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
                        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "IdentityBearer")));
                    }
                }
                catch (HttpRequestException) { }
            }
            await storage.RemoveAsync("accessToken");
            await storage.RemoveAsync("refreshToken");
            return Anonymous;
        }
    }
    private async Task<bool> TryRefreshAsync()
    {
        var refreshToken = await storage.GetAsync("refreshToken");
        if (string.IsNullOrWhiteSpace(refreshToken)) return false;
        var response = await http.PostAsJsonAsync("identity/refresh", new { refreshToken });
        if (!response.IsSuccessStatusCode) return false;
        var tokens = await response.Content.ReadFromJsonAsync<LoginResponse>();
        if (tokens is null) return false;
        await storage.SetAsync("accessToken", tokens.AccessToken);
        await storage.SetAsync("refreshToken", tokens.RefreshToken);
        return true;
    }
    public void NotifyChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
}
