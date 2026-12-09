using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Shared;

namespace Scouts.Api.Services;

/// <summary>
/// THE single place that decides "what can the current user touch".
///
/// Rules (see docs/PERMISSIONS.md):
///  - SuperAdmin: everything.
///  - A leader/assistant assigned to a GROUP manages that group, all its sectors and all their teams.
///  - Assigned to a SECTOR: manages the sector and all its teams (members, meetings, attendance...).
///  - Assigned to a TEAM: manages that team (members, meetings, attendance...).
///  - Assigning other leaders needs a *Leader* position (not Assistant) covering the target scope.
///
/// IMPORTANT: controllers use [Authorize] (any signed-in user) + these checks, NOT [Authorize(Roles=...)].
/// Role claims inside bearer tokens are stale until the user signs in again, while assignments are read
/// from the database on every request, so a newly assigned leader gets access immediately.
/// The result is cached for the lifetime of the request (service is Scoped).
/// </summary>
public sealed class ScopeAccessService(AppDbContext db, IHttpContextAccessor accessor, UserManager<ApplicationUser> users)
{
    private PermissionsDto? _cached;
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    public string? UserId => users.GetUserId(Principal);
    public bool IsSuperAdmin => Principal.IsInRole(AppRoles.SuperAdmin);

    public async Task<PermissionsDto> GetAsync(CancellationToken ct = default)
    {
        if (_cached is not null) return _cached;
        if (IsSuperAdmin)
        {
            // Lists are not needed for SuperAdmin: every CanManage* returns true.
            return _cached = new PermissionsDto(true, [], [], await db.Teams.Select(x => x.Id).ToListAsync(ct), [], [], []);
        }

        var userId = UserId;
        var leaderId = userId is null ? null : await db.Users.Where(x => x.Id == userId).Select(x => x.LeaderId).SingleOrDefaultAsync(ct);
        if (leaderId is null) return _cached = PermissionsDto.None;

        var assignments = await db.LeaderAssignments.AsNoTracking()
            .Where(x => x.LeaderId == leaderId && x.IsActive && x.Leader.IsActive)
            .Select(x => new { x.ScopeType, x.ScopeId, IsAssistant = x.LeadershipPosition.RoleName.EndsWith("Assistant") })
            .ToListAsync(ct);

        var all = await ExpandAsync(assignments.Select(a => (a.ScopeType, a.ScopeId)).ToList(), ct);
        var lead = await ExpandAsync(assignments.Where(a => !a.IsAssistant).Select(a => (a.ScopeType, a.ScopeId)).ToList(), ct);
        return _cached = new PermissionsDto(false, all.Groups, all.Sectors, all.Teams, lead.Groups, lead.Sectors, lead.Teams);
    }

    /// <summary>Expands assignments downwards: group -> sectors -> teams. Only active entities.</summary>
    private async Task<(List<int> Groups, List<int> Sectors, List<int> Teams)> ExpandAsync(List<(ScopeType Type, int Id)> scopes, CancellationToken ct)
    {
        if (scopes.Count == 0) return ([], [], []);
        var groupIds = scopes.Where(x => x.Type == ScopeType.Group).Select(x => x.Id).ToList();
        var directSectors = scopes.Where(x => x.Type == ScopeType.Sector).Select(x => x.Id).ToList();
        var directTeams = scopes.Where(x => x.Type == ScopeType.Team).Select(x => x.Id).ToList();

        var sectorIds = await db.Sectors.Where(x => x.IsActive && (groupIds.Contains(x.GroupId) || directSectors.Contains(x.Id))).Select(x => x.Id).ToListAsync(ct);
        var teamIds = await db.Teams.Where(x => x.IsActive && (sectorIds.Contains(x.SectorId) || directTeams.Contains(x.Id))).Select(x => x.Id).ToListAsync(ct);
        return (groupIds, sectorIds, teamIds);
    }

    // ---- Convenience helpers used by controllers -------------------------------------------------
    public async Task<HashSet<int>> GetAllowedTeamIdsAsync(CancellationToken ct = default) => (await GetAsync(ct)).TeamIds.ToHashSet();
    public async Task<bool> CanAccessTeamAsync(int teamId, CancellationToken ct = default) => (await GetAsync(ct)).CanManageTeam(teamId);
    public async Task<bool> CanManageSectorAsync(int sectorId, CancellationToken ct = default) => (await GetAsync(ct)).CanManageSector(sectorId);
    public async Task<bool> CanManageGroupAsync(int groupId, CancellationToken ct = default) => (await GetAsync(ct)).CanManageGroup(groupId);

    /// <summary>Can the user create/remove leader assignments on this scope? Needs a Leader (not Assistant) position covering it.</summary>
    public async Task<bool> CanAssignOnScopeAsync(ScopeType type, int scopeId, CancellationToken ct = default)
    {
        var p = await GetAsync(ct);
        if (p.IsSuperAdmin) return true;
        return type switch
        {
            ScopeType.Group => p.LeadGroupIds.Contains(scopeId),
            ScopeType.Sector => p.LeadSectorIds.Contains(scopeId),
            ScopeType.Team => p.LeadTeamIds.Contains(scopeId),
            _ => false
        };
    }

    /// <summary>True when the user manages at least one scope (any leader position) – used for "is a leader at all" checks.</summary>
    public async Task<bool> IsAnyLeaderAsync(CancellationToken ct = default)
    {
        var p = await GetAsync(ct);
        return p.IsSuperAdmin || p.GroupIds.Count > 0 || p.SectorIds.Count > 0 || p.TeamIds.Count > 0;
    }
}
