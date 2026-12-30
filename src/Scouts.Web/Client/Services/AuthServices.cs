using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Scouts.Shared;

namespace Scouts.Web.Client.Services;

// The bearer token is added (and refreshed on 401) by ApiHttpHandler - not here.

/// <summary>Sign in / sign out. Errors come back as translated text (null = wrong email or password).</summary>
public sealed class AuthService(HttpClient http, BrowserStorage storage, AuthenticationStateProvider stateProvider, PermissionService perms, ProfileService profile, TokenRefresher refresher)
{
    /// <summary>Throws ServerUnavailableException when the API cannot be reached (Login.razor shows ApiErrors.Describe).</summary>
    public async Task<(bool Success, string? Error)> LoginAsync(string email, string password)
    {
        using var response = await http.PostAsJsonAsync("identity/login?useCookies=false", new LoginRequest(email, password));
        if (!response.IsSuccessStatusCode) return (false, await LoginErrorAsync(response));
        var tokens = await response.Content.ReadFromJsonAsync<LoginResponse>();
        if (tokens is null) return (false, ApiErrors.Text("Error_Unknown"));
        await storage.SetAsync("accessToken", tokens.AccessToken); await storage.SetAsync("refreshToken", tokens.RefreshToken);
        perms.Reset(); profile.Reset(); refresher.Reset();
        ((JwtAuthenticationStateProvider)stateProvider).NotifyChanged(); return (true, null);
    }

    public async Task LogoutAsync()
    {
        perms.Reset(); profile.Reset();
        await storage.RemoveAsync("accessToken"); await storage.RemoveAsync("refreshToken"); await storage.RemoveAsync(JwtAuthenticationStateProvider.CachedUserKey);
        ((JwtAuthenticationStateProvider)stateProvider).NotifyChanged();
    }

    // Identity answers 401 with ProblemDetails detail "LockedOut" (5 failed tries -> 15 min, Program.cs) or "Failed".
    private static async Task<string?> LoginErrorAsync(HttpResponseMessage response)
    {
        if (response.StatusCode != HttpStatusCode.Unauthorized) return await ApiErrors.ReadAsync(response);
        var body = await response.Content.ReadAsStringAsync();
        return body.Contains("LockedOut", StringComparison.OrdinalIgnoreCase) ? ApiErrors.Text("AccountLocked") : null;
    }
}

/// <summary>
/// Who is signed in (GET api/auth/me). Rules:
///  - Only a REAL rejection (401 after ApiHttpHandler's refresh attempt failed) clears the tokens = signs out.
///  - Server down / timeout / 5xx: tokens are KEPT and the last known user (cached in localStorage) is used, so the app
///    still opens and the offline banner explains. (Before, a server outage at startup signed everyone out.)
/// </summary>
public sealed class JwtAuthenticationStateProvider(BrowserStorage storage, HttpClient http) : AuthenticationStateProvider
{
    public const string CachedUserKey = "currentUser";
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var token = await storage.GetAsync("accessToken");
        if (string.IsNullOrWhiteSpace(token)) return Anonymous;
        try
        {
            var user = await http.GetFromJsonAsync<CurrentUserDto>("api/auth/me");
            if (user is null) return Anonymous;
            await storage.SetAsync(CachedUserKey, JsonSerializer.Serialize(user));
            return Build(user);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            await storage.RemoveAsync("accessToken");
            await storage.RemoveAsync("refreshToken");
            await storage.RemoveAsync(CachedUserKey);
            return Anonymous;
        }
        catch (Exception)
        {
            return await ReadCachedUserAsync() is { } cached ? Build(cached) : Anonymous;
        }
    }

    public void NotifyChanged() => NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());

    private async Task<CurrentUserDto?> ReadCachedUserAsync()
    {
        try { return await storage.GetAsync(CachedUserKey) is { Length: > 0 } json ? JsonSerializer.Deserialize<CurrentUserDto>(json) : null; }
        catch (Exception) { return null; }
    }

    private static AuthenticationState Build(CurrentUserDto user)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.DisplayName), new(ClaimTypes.Email, user.Email) };
        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, "IdentityBearer")));
    }
}
