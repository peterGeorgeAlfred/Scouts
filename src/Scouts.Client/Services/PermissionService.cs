using System.Net.Http.Json;
using Scouts.Shared;

namespace Scouts.Client.Services;

/// <summary>
/// Caches GET api/auth/permissions for the signed-in user (what groups/sectors/teams they manage).
/// UI ONLY: used to hide menu items/buttons. The API re-checks every request (ScopeAccessService).
/// Loaded by MainLayout before any page renders; cleared on login/logout.
/// </summary>
public sealed class PermissionService(HttpClient http)
{
    public PermissionsDto Current { get; private set; } = PermissionsDto.None;
    public bool Loaded { get; private set; }

    public bool IsAnyLeader => Current.IsSuperAdmin || Current.TeamIds.Count > 0 || Current.SectorIds.Count > 0 || Current.GroupIds.Count > 0;

    public async Task EnsureLoadedAsync()
    {
        if (Loaded) return;
        try { Current = await http.GetFromJsonAsync<PermissionsDto>("api/auth/permissions") ?? PermissionsDto.None; }
        catch { Current = PermissionsDto.None; }
        Loaded = true;
    }

    /// <summary>Call after login/logout or after changing your own assignments.</summary>
    public void Reset() { Current = PermissionsDto.None; Loaded = false; }
}
