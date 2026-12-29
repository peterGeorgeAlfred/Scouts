using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

/// <summary>Teams (فرقة) CRUD. Create/delete need the parent sector in scope; edit needs the team in scope
/// (a team leader may edit their own team's name/colour/grades). Delete = soft delete, refused while it has active members.</summary>
[ApiController, Route("api/teams"), Authorize]
public sealed class TeamsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TeamListDto>>> Get([FromQuery] PagedQuery q, [FromQuery] int? sectorId, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        var query = db.Teams.AsNoTracking().Where(x => x.IsActive && x.Sector.IsActive && (p.HasFullAccess || p.TeamIds.Contains(x.Id)));
        if (sectorId.HasValue) query = query.Where(x => x.SectorId == sectorId);
        if (q.Term is { } t) query = query.Where(x => x.NameAr.Contains(t) || x.NameEn.Contains(t) || x.Sector.NameAr.Contains(t) || x.Sector.NameEn.Contains(t));
        return await query.OrderBy(x => x.Sector.NameEn).ThenBy(x => x.NameEn).Select(Map).ToPagedAsync(q, ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TeamListDto>> GetById(int id, CancellationToken ct)
    {
        if (!await access.CanAccessTeamAsync(id, ct)) return Forbid();
        var dto = await db.Teams.AsNoTracking().Where(x => x.Id == id && x.IsActive).Select(Map).SingleOrDefaultAsync(ct);
        return dto is null ? NotFound() : dto;
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(TeamRequest r, CancellationToken ct)
    {
        if (!await db.Sectors.AnyAsync(x => x.Id == r.SectorId && x.IsActive, ct)) return BadRequest("Sector not found.");
        if (!await access.CanManageSectorAsync(r.SectorId, ct)) return Forbid();
        var grades = await ValidGrades(r, ct); if (grades is null) return BadRequest("One or more grades are invalid.");
        var entity = new Team();
        Apply(entity, r);
        entity.AllowedGrades = grades.Select(id => new TeamGrade { AcademicGradeId = id }).ToList();
        db.Teams.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/teams/{entity.Id}", entity.Id);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TeamRequest r, CancellationToken ct)
    {
        var entity = await db.Teams.Include(x => x.AllowedGrades).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        if (!await access.CanAccessTeamAsync(id, ct)) return Forbid();
        if (r.SectorId != entity.SectorId && !await access.CanManageSectorAsync(r.SectorId, ct)) return Forbid();
        if (!await db.Sectors.AnyAsync(x => x.Id == r.SectorId && x.IsActive, ct)) return BadRequest("Sector not found.");
        var grades = await ValidGrades(r, ct); if (grades is null) return BadRequest("One or more grades are invalid.");
        Apply(entity, r);
        // Replace the grade set (composite key TeamId+GradeId, so remove + add).
        entity.AllowedGrades.Clear();
        foreach (var g in grades) entity.AllowedGrades.Add(new TeamGrade { TeamId = id, AcademicGradeId = g });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await db.Teams.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        if (!await access.CanManageSectorAsync(entity.SectorId, ct)) return Forbid();
        if (await db.Members.AnyAsync(x => x.TeamId == id && x.Status == MemberStatus.Active, ct)) return Conflict("Move or deactivate the team's members first.");
        entity.IsActive = false; await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static readonly System.Linq.Expressions.Expression<Func<Team, TeamListDto>> Map = x => new TeamListDto(
        x.Id, x.SectorId, x.Sector.NameAr, x.Sector.NameEn, x.NameAr, x.NameEn, x.Color, x.DefaultGenderId,
        x.AllowedGrades.Select(g => g.AcademicGradeId).ToList(), x.Members.Count(m => m.Status == MemberStatus.Active));

    private async Task<List<int>?> ValidGrades(TeamRequest r, CancellationToken ct)
    {
        var ids = r.GradeIds.Distinct().ToList();
        var valid = await db.AcademicGrades.Where(x => ids.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        return valid.Count == ids.Count ? valid : null;
    }

    private static void Apply(Team x, TeamRequest r)
    {
        x.SectorId = r.SectorId; x.NameAr = r.NameAr.Trim(); x.NameEn = r.NameEn.Trim(); x.Color = r.Color; x.DefaultGenderId = r.DefaultGenderId;
    }
}
