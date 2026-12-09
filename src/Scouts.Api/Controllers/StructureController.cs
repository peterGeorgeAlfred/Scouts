using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/structure"), Authorize]
public sealed class StructureController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StructureDto>> Get(CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        var groups = await db.ScoutGroups.AsNoTracking().Where(x => x.IsActive)
            .Select(g => new GroupDto(g.Id, g.NameAr, g.NameEn, g.Address, g.Phone,
                g.Sectors.Where(s => s.IsActive).Select(s => new SectorDto(s.Id, s.GroupId, s.NameAr, s.NameEn, s.Color,
                    s.Teams.Where(t => t.IsActive && allowed.Contains(t.Id)).Select(t => new TeamDto(t.Id, t.SectorId, t.NameAr, t.NameEn, t.Color, t.DefaultGenderId,
                        t.AllowedGrades.Select(x => x.AcademicGradeId).ToList(), t.Members.Count(m => m.Status == MemberStatus.Active))).ToList())).ToList()))
            .ToListAsync(ct);
        return new StructureDto(groups.Where(g => access.IsSuperAdmin || g.Sectors.Any(s => s.Teams.Count > 0)).ToList());
    }

    [HttpPost("groups"), Authorize(Roles = AppRoles.SuperAdmin)]
    public async Task<ActionResult<int>> CreateGroup(GroupRequest request, CancellationToken ct)
    {
        var entity = new ScoutGroup { NameAr = request.NameAr.Trim(), NameEn = request.NameEn.Trim(), Address = request.Address?.Trim(), Phone = request.Phone?.Trim() };
        db.ScoutGroups.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/structure/groups/{entity.Id}", entity.Id);
    }

    [HttpPost("sectors"), Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.GroupLeader)]
    public async Task<ActionResult<int>> CreateSector(SectorRequest request, CancellationToken ct)
    {
        if (!await db.ScoutGroups.AnyAsync(x => x.Id == request.GroupId && x.IsActive, ct)) return BadRequest("Group not found.");
        if (!access.IsSuperAdmin && !await UserCanAccessGroup(request.GroupId, ct)) return Forbid();
        var entity = new Sector { GroupId = request.GroupId, NameAr = request.NameAr.Trim(), NameEn = request.NameEn.Trim(), Color = request.Color };
        db.Sectors.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/structure/sectors/{entity.Id}", entity.Id);
    }

    [HttpPost("teams"), Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.GroupLeader + "," + AppRoles.SectorLeader)]
    public async Task<ActionResult<int>> CreateTeam(TeamRequest request, CancellationToken ct)
    {
        var sector = await db.Sectors.AsNoTracking().SingleOrDefaultAsync(x => x.Id == request.SectorId && x.IsActive, ct);
        if (sector is null) return BadRequest("Sector not found.");
        if (!access.IsSuperAdmin && !await UserCanAccessSector(request.SectorId, ct)) return Forbid();
        var validGradeIds = await db.AcademicGrades.Where(x => request.GradeIds.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        if (validGradeIds.Count != request.GradeIds.Distinct().Count()) return BadRequest("One or more grades are invalid.");
        var entity = new Team { SectorId = request.SectorId, NameAr = request.NameAr.Trim(), NameEn = request.NameEn.Trim(), Color = request.Color, DefaultGenderId = request.DefaultGenderId };
        entity.AllowedGrades = validGradeIds.Select(id => new TeamGrade { AcademicGradeId = id }).ToList();
        db.Teams.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/structure/teams/{entity.Id}", entity.Id);
    }

    private async Task<bool> UserCanAccessGroup(int groupId, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        return await db.Teams.AnyAsync(x => x.Sector.GroupId == groupId && allowed.Contains(x.Id), ct);
    }
    private async Task<bool> UserCanAccessSector(int sectorId, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        return await db.Teams.AnyAsync(x => x.SectorId == sectorId && allowed.Contains(x.Id), ct)
            || await db.LeaderAssignments.AnyAsync(x => x.ScopeType == ScopeType.Sector && x.ScopeId == sectorId && x.LeaderId == db.Users.Where(u => u.Id == access.UserId).Select(u => u.LeaderId).FirstOrDefault(), ct);
    }
}
