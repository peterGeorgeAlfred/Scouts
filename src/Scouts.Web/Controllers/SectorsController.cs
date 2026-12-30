using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;
using Scouts.Web.Services;
using Scouts.Shared;

namespace Scouts.Web.Controllers;

/// <summary>Sectors (قطاع) CRUD. Create/delete need the parent group in scope; edit needs the sector in scope
/// (so a sector leader can rename their own sector). Delete = soft delete, refused while active teams exist.</summary>
[ApiController, Route("api/sectors"), Authorize]
public sealed class SectorsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<SectorListDto>>> Get([FromQuery] PagedQuery q, [FromQuery] int? groupId, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        var query = db.Sectors.AsNoTracking().Where(x => x.IsActive && x.Group.IsActive && (p.HasFullAccess || p.SectorIds.Contains(x.Id)));
        if (groupId.HasValue) query = query.Where(x => x.GroupId == groupId);
        if (q.Term is { } t) query = query.Where(x => x.NameAr.Contains(t) || x.NameEn.Contains(t) || x.Group.NameAr.Contains(t) || x.Group.NameEn.Contains(t));
        return await query.OrderBy(x => x.Group.NameEn).ThenBy(x => x.NameEn)
            .Select(x => new SectorListDto(x.Id, x.GroupId, x.Group.NameAr, x.Group.NameEn, x.NameAr, x.NameEn, x.Color, x.Teams.Count(t => t.IsActive)))
            .ToPagedAsync(q, ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SectorListDto>> GetById(int id, CancellationToken ct)
    {
        if (!await access.CanManageSectorAsync(id, ct)) return Forbid();
        var dto = await db.Sectors.AsNoTracking().Where(x => x.Id == id && x.IsActive)
            .Select(x => new SectorListDto(x.Id, x.GroupId, x.Group.NameAr, x.Group.NameEn, x.NameAr, x.NameEn, x.Color, x.Teams.Count(t => t.IsActive))).SingleOrDefaultAsync(ct);
        return dto is null ? NotFound() : dto;
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(SectorRequest r, CancellationToken ct)
    {
        if (!await db.ScoutGroups.AnyAsync(x => x.Id == r.GroupId && x.IsActive, ct)) return BadRequest("Group not found.");
        if (!await access.CanManageGroupAsync(r.GroupId, ct)) return Forbid();
        var entity = new Sector();
        Apply(entity, r);
        db.Sectors.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/sectors/{entity.Id}", entity.Id);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SectorRequest r, CancellationToken ct)
    {
        var entity = await db.Sectors.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        if (!await access.CanManageSectorAsync(id, ct)) return Forbid();
        // Moving a sector to another group needs rights on the target group.
        if (r.GroupId != entity.GroupId && !await access.CanManageGroupAsync(r.GroupId, ct)) return Forbid();
        if (!await db.ScoutGroups.AnyAsync(x => x.Id == r.GroupId && x.IsActive, ct)) return BadRequest("Group not found.");
        Apply(entity, r); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await db.Sectors.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        if (!await access.CanManageGroupAsync(entity.GroupId, ct)) return Forbid();
        if (await db.Teams.AnyAsync(x => x.SectorId == id && x.IsActive, ct)) return Conflict("Delete or move the sector's teams first.");
        entity.IsActive = false; await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static void Apply(Sector x, SectorRequest r)
    {
        x.GroupId = r.GroupId; x.NameAr = r.NameAr.Trim(); x.NameEn = r.NameEn.Trim(); x.Color = r.Color;
    }
}
