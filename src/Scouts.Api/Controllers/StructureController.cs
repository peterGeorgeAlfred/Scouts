using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

/// <summary>Read-only tree (group -> sectors -> teams) limited to the user's scope.
/// Used by the client for dropdowns (team/sector pickers) and the Structure overview page.
/// CRUD lives in GroupsController / SectorsController / TeamsController.</summary>
[ApiController, Route("api/structure"), Authorize]
public sealed class StructureController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StructureDto>> Get(CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        var all = p.HasFullAccess;
        // Sector/team leaders also see the parent group/sector names (read-only) so the tree makes sense.
        var groups = await db.ScoutGroups.AsNoTracking().Where(g => g.IsActive && (all || p.GroupIds.Contains(g.Id) || g.Sectors.Any(s => p.SectorIds.Contains(s.Id) || s.Teams.Any(t => p.TeamIds.Contains(t.Id)))))
            .OrderBy(g => g.NameEn)
            .Select(g => new GroupDto(g.Id, g.NameAr, g.NameEn, g.Address, g.Phone,
                g.Sectors.Where(s => s.IsActive && (all || p.SectorIds.Contains(s.Id) || s.Teams.Any(t => p.TeamIds.Contains(t.Id)))).OrderBy(s => s.NameEn)
                    .Select(s => new SectorDto(s.Id, s.GroupId, s.NameAr, s.NameEn, s.Color,
                        s.Teams.Where(t => t.IsActive && (all || p.TeamIds.Contains(t.Id))).OrderBy(t => t.NameEn)
                            .Select(t => new TeamDto(t.Id, t.SectorId, t.NameAr, t.NameEn, t.Color, t.DefaultGenderId,
                                t.AllowedGrades.Select(x => x.AcademicGradeId).ToList(), t.Members.Count(m => m.Status == MemberStatus.Active))).ToList())).ToList()))
            .ToListAsync(ct);
        return new StructureDto(groups);
    }
}
