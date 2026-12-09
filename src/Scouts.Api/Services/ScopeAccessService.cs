using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Shared;

namespace Scouts.Api.Services;

public sealed class ScopeAccessService(AppDbContext db, IHttpContextAccessor accessor, UserManager<ApplicationUser> users)
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();
    public string? UserId => users.GetUserId(Principal);
    public bool IsSuperAdmin => Principal.IsInRole(AppRoles.SuperAdmin);

    public async Task<HashSet<int>> GetAllowedTeamIdsAsync(CancellationToken cancellationToken = default)
    {
        if (IsSuperAdmin) return (await db.Teams.AsNoTracking().Select(x => x.Id).ToListAsync(cancellationToken)).ToHashSet();
        var userId = UserId;
        if (userId is null) return [];
        var leaderId = await db.Users.Where(x => x.Id == userId).Select(x => x.LeaderId).SingleOrDefaultAsync(cancellationToken);
        if (leaderId is null) return [];
        var assignments = await db.LeaderAssignments.AsNoTracking().Where(x => x.LeaderId == leaderId && x.IsActive).ToListAsync(cancellationToken);
        var teamIds = assignments.Where(x => x.ScopeType == ScopeType.Team).Select(x => x.ScopeId).ToHashSet();
        var sectorIds = assignments.Where(x => x.ScopeType == ScopeType.Sector).Select(x => x.ScopeId).ToList();
        var groupIds = assignments.Where(x => x.ScopeType == ScopeType.Group).Select(x => x.ScopeId).ToList();
        teamIds.UnionWith(await db.Teams.Where(x => sectorIds.Contains(x.SectorId) || groupIds.Contains(x.Sector.GroupId)).Select(x => x.Id).ToListAsync(cancellationToken));
        return teamIds;
    }

    public async Task<bool> CanAccessTeamAsync(int teamId, CancellationToken cancellationToken = default) =>
        (await GetAllowedTeamIdsAsync(cancellationToken)).Contains(teamId);
}
