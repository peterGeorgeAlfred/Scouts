using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;
using Scouts.Web.Services;
using Scouts.Shared;

namespace Scouts.Web.Controllers;

/// <summary>Groups CRUD. Create/delete = full access only (SuperAdmin or Admin role, read from the DB by ScopeAccessService).
/// Edit = full access or a leader assigned to the group.
/// Delete is a soft delete (IsActive=false) and is refused while the group still has active sectors.</summary>
[ApiController, Route("api/groups"), Authorize]
public sealed class GroupsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<GroupListDto>>> Get([FromQuery] PagedQuery q, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        var query = db.ScoutGroups.AsNoTracking().Where(x => x.IsActive && (p.HasFullAccess || p.GroupIds.Contains(x.Id)));
        if (q.Term is { } t) query = query.Where(x => x.NameAr.Contains(t) || x.NameEn.Contains(t) || (x.Phone != null && x.Phone.Contains(t)));
        return await query.OrderBy(x => x.NameEn)
            .Select(x => new GroupListDto(x.Id, x.NameAr, x.NameEn, x.Address, x.Phone, x.Sectors.Count(s => s.IsActive)))
            .ToPagedAsync(q, ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<GroupListDto>> GetById(int id, CancellationToken ct)
    {
        if (!await access.CanManageGroupAsync(id, ct)) return Forbid();
        var dto = await db.ScoutGroups.AsNoTracking().Where(x => x.Id == id && x.IsActive)
            .Select(x => new GroupListDto(x.Id, x.NameAr, x.NameEn, x.Address, x.Phone, x.Sectors.Count(s => s.IsActive))).SingleOrDefaultAsync(ct);
        return dto is null ? NotFound() : dto;
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(GroupRequest r, CancellationToken ct)
    {
        if (!(await access.GetAsync(ct)).HasFullAccess) return Forbid();
        var entity = new ScoutGroup();
        Apply(entity, r);
        db.ScoutGroups.Add(entity); await db.SaveChangesAsync(ct);
        return Created($"api/groups/{entity.Id}", entity.Id);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, GroupRequest r, CancellationToken ct)
    {
        if (!await access.CanManageGroupAsync(id, ct)) return Forbid();
        var entity = await db.ScoutGroups.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        Apply(entity, r); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        if (!(await access.GetAsync(ct)).HasFullAccess) return Forbid();
        var entity = await db.ScoutGroups.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (entity is null) return NotFound();
        if (await db.Sectors.AnyAsync(x => x.GroupId == id && x.IsActive, ct)) return Conflict("Delete or move the group's sectors first.");
        entity.IsActive = false; await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static void Apply(ScoutGroup x, GroupRequest r)
    {
        x.NameAr = r.NameAr.Trim(); x.NameEn = r.NameEn.Trim(); x.Address = r.Address?.Trim(); x.Phone = r.Phone?.Trim();
    }
}
