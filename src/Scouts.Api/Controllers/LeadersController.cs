using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

/// <summary>
/// Leaders CRUD + assignments.
///  - List: leaders assigned inside my scope, plus unassigned leaders when I can assign (so I can pick them).
///  - Create: anyone who can assign leaders (has a Leader position somewhere) or SuperAdmin.
///  - Edit/Delete: SuperAdmin, or a user who can assign on EVERY active assignment of that leader. Users may edit themselves.
///  - Assign/Unassign: needs a Leader (not Assistant) position covering the target scope (ScopeAccessService.CanAssignOnScopeAsync).
///  Delete is soft: leader + assignments deactivated, Identity roles removed, account locked.
/// </summary>
[ApiController, Route("api/leaders"), Authorize]
public sealed class LeadersController(AppDbContext db, ScopeAccessService access, FileStorageService files, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<LeaderDto>>> Get([FromQuery] PagedQuery q, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        if (!await access.IsAnyLeaderAsync(ct)) return Forbid();
        var query = db.Leaders.AsNoTracking().Where(x => x.IsActive);
        if (!p.HasFullAccess)
        {
            var canAssign = p.CanAssignLeaders;
            query = query.Where(x => x.Assignments.Any(a => a.IsActive &&
                    (a.ScopeType == ScopeType.Team && p.TeamIds.Contains(a.ScopeId) || a.ScopeType == ScopeType.Sector && p.SectorIds.Contains(a.ScopeId) || a.ScopeType == ScopeType.Group && p.GroupIds.Contains(a.ScopeId)))
                || canAssign && !x.Assignments.Any(a => a.IsActive));
        }
        if (q.Term is { } t) query = query.Where(x => x.FullNameAr.Contains(t) || x.FullNameEn.Contains(t) || x.Mobile.Contains(t) || (x.Email != null && x.Email.Contains(t)));
        var page = await query.OrderBy(x => x.FullNameEn).Select(Map).ToPagedAsync(q, ct);
        return new PagedResult<LeaderDto>(await WithScopeNames(page.Items, ct), page.TotalCount);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<LeaderDto>> GetById(int id, CancellationToken ct)
    {
        var dto = await db.Leaders.AsNoTracking().Where(x => x.Id == id && x.IsActive).Select(Map).SingleOrDefaultAsync(ct);
        if (dto is null) return NotFound();
        if (!await IsSelf(id, ct) && !await CanEditLeader(id, ct)) return Forbid();
        return (await WithScopeNames([dto], ct))[0];
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(LeaderRequest request, CancellationToken ct)
    {
        if (!(await access.GetAsync(ct)).CanAssignLeaders) return Forbid();
        if (string.IsNullOrWhiteSpace(request.TemporaryPassword)) return BadRequest("A temporary password of at least 12 characters is required.");
        if (await users.FindByEmailAsync(request.Email) is not null) return Conflict("An account with this email already exists.");
        if (!await db.Genders.AnyAsync(x => x.Id == request.GenderId, ct)) return BadRequest("Gender not found.");
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<int>>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var leader = new Leader(); Apply(leader, request);
            db.Leaders.Add(leader); await db.SaveChangesAsync(ct);
            var user = new ApplicationUser { UserName = leader.Email, Email = leader.Email, EmailConfirmed = true, PhoneNumber = leader.Mobile, DisplayName = leader.FullNameEn, LeaderId = leader.Id };
            var result = await users.CreateAsync(user, request.TemporaryPassword);
            if (!result.Succeeded) { await transaction.RollbackAsync(ct); return BadRequest(result.Errors.Select(x => x.Description)); }
            await transaction.CommitAsync(ct);
            return Created($"api/leaders/{leader.Id}", leader.Id);
        });
    }

    /// <summary>Updates profile data. Email change is applied to the Identity account too. Password is NOT changed here.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, LeaderRequest request, CancellationToken ct)
    {
        var leader = await db.Leaders.SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (leader is null) return NotFound();
        if (!await IsSelf(id, ct) && !await CanEditLeader(id, ct)) return Forbid();
        if (!await db.Genders.AnyAsync(x => x.Id == request.GenderId, ct)) return BadRequest("Gender not found.");
        var user = await db.Users.SingleOrDefaultAsync(x => x.LeaderId == id, ct);
        var newEmail = request.Email.Trim();
        if (user is not null && !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            if (user.IsProtectedAccount) return Conflict("The protected account email cannot be changed here.");
            if (await users.FindByEmailAsync(newEmail) is not null) return Conflict("An account with this email already exists.");
            user.Email = newEmail; user.UserName = newEmail;
            var r = await users.UpdateAsync(user); if (!r.Succeeded) return BadRequest(r.Errors.Select(x => x.Description));
        }
        Apply(leader, request);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var leader = await db.Leaders.Include(x => x.Assignments).ThenInclude(a => a.LeadershipPosition).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (leader is null) return NotFound();
        if (await IsSelf(id, ct)) return BadRequest("You cannot delete your own leader profile.");
        if (!await CanEditLeader(id, ct)) return Forbid();
        var user = await db.Users.SingleOrDefaultAsync(x => x.LeaderId == id, ct);
        if (user?.IsProtectedAccount == true) return Conflict("The protected account cannot be deleted.");
        leader.IsActive = false;
        foreach (var a in leader.Assignments) a.IsActive = false;
        await db.SaveChangesAsync(ct);
        if (user is not null)
        {
            var roles = leader.Assignments.Select(a => a.LeadershipPosition.RoleName).Distinct().ToList();
            await users.RemoveFromRolesAsync(user, roles.Where(r => r != AppRoles.SuperAdmin));
            await users.SetLockoutEnabledAsync(user, true);
            await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        }
        return NoContent();
    }

    [HttpPost("assignments")]
    public async Task<ActionResult<int>> Assign(LeaderAssignmentRequest request, CancellationToken ct)
    {
        var leader = await db.Leaders.SingleOrDefaultAsync(x => x.Id == request.LeaderId && x.IsActive, ct);
        var position = await db.LeadershipPositions.SingleOrDefaultAsync(x => x.Id == request.LeadershipPositionId, ct);
        if (leader is null || position is null) return BadRequest("Leader or position not found.");
        if (position.ScopeType != request.ScopeType) return BadRequest("The leadership position does not match the selected scope type.");
        if (!await ScopeExists(request.ScopeType, request.ScopeId, ct)) return BadRequest("Scope not found.");
        if (!await access.CanAssignOnScopeAsync(request.ScopeType, request.ScopeId, ct)) return Forbid();

        var assignment = await db.LeaderAssignments.SingleOrDefaultAsync(x => x.LeaderId == request.LeaderId && x.ScopeType == request.ScopeType && x.ScopeId == request.ScopeId && x.LeadershipPositionId == request.LeadershipPositionId, ct);
        if (assignment is null)
        {
            assignment = new LeaderAssignment { LeaderId = request.LeaderId, ScopeType = request.ScopeType, ScopeId = request.ScopeId, LeadershipPositionId = request.LeadershipPositionId };
            db.LeaderAssignments.Add(assignment);
        }
        assignment.IsActive = true;
        await db.SaveChangesAsync(ct);
        // Keep the Identity role in sync (the client menu reads roles). Was skipped for re-activated assignments before - fixed.
        var user = await db.Users.SingleOrDefaultAsync(x => x.LeaderId == leader.Id, ct);
        if (user is not null && !await users.IsInRoleAsync(user, position.RoleName)) await users.AddToRoleAsync(user, position.RoleName);
        return Ok(assignment.Id);
    }

    [HttpDelete("assignments/{id:int}")]
    public async Task<IActionResult> RemoveAssignment(int id, CancellationToken ct)
    {
        var assignment = await db.LeaderAssignments.Include(x => x.LeadershipPosition).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (assignment is null) return NotFound();
        if (!await access.CanAssignOnScopeAsync(assignment.ScopeType, assignment.ScopeId, ct)) return Forbid();
        assignment.IsActive = false; await db.SaveChangesAsync(ct);
        var hasAnother = await db.LeaderAssignments.AnyAsync(x => x.LeaderId == assignment.LeaderId && x.IsActive && x.LeadershipPosition.RoleName == assignment.LeadershipPosition.RoleName, ct);
        var user = await db.Users.SingleOrDefaultAsync(x => x.LeaderId == assignment.LeaderId, ct);
        if (!hasAnother && user is not null) await users.RemoveFromRoleAsync(user, assignment.LeadershipPosition.RoleName);
        return NoContent();
    }

    [HttpPost("{id:int}/profile-image")]
    public async Task<ActionResult<string>> UploadProfileImage(int id, IFormFile file, CancellationToken ct) => await Upload(id, file, true, "leaders", ct);

    [HttpPost("{id:int}/birth-certificate")]
    public async Task<ActionResult<string>> UploadBirthCertificate(int id, IFormFile file, CancellationToken ct) => await Upload(id, file, false, "birth-certificates", ct);

    private async Task<ActionResult<string>> Upload(int id, IFormFile file, bool imageOnly, string category, CancellationToken ct)
    {
        var leader = await db.Leaders.SingleOrDefaultAsync(x => x.Id == id, ct); if (leader is null) return NotFound();
        if (!await IsSelf(id, ct) && !await CanEditLeader(id, ct)) return Forbid();
        try
        {
            var path = await files.SaveAsync(file, category, imageOnly, ct);
            if (imageOnly) leader.ProfileImagePath = path; else leader.BirthCertificatePath = path;
            await db.SaveChangesAsync(ct); return path;
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    // ---------------------------------------------------------------- helpers
    private static readonly System.Linq.Expressions.Expression<Func<Leader, LeaderDto>> Map = x => new LeaderDto(
        x.Id, x.FullNameAr, x.FullNameEn, x.Mobile, x.Email, x.GenderId, x.ProfileImagePath, x.BirthCertificatePath,
        x.Assignments.Where(a => a.IsActive).Select(a => new LeaderAssignmentDto(a.Id, a.ScopeType, a.ScopeId, a.LeadershipPositionId, a.LeadershipPosition.NameAr, a.LeadershipPosition.NameEn, a.LeadershipPosition.RoleName, "", "")).ToList(),
        x.BirthDate, x.JoinDate, x.NationalId, x.Address);

    private static void Apply(Leader x, LeaderRequest r)
    {
        x.FullNameAr = r.FullNameAr.Trim(); x.FullNameEn = r.FullNameEn.Trim(); x.Mobile = r.Mobile.Trim(); x.Email = r.Email.Trim();
        x.BirthDate = r.BirthDate; x.JoinDate = r.JoinDate; x.GenderId = r.GenderId; x.NationalId = r.NationalId?.Trim(); x.Address = r.Address?.Trim();
    }

    private Task<bool> IsSelf(int leaderId, CancellationToken ct) => db.Users.AnyAsync(x => x.Id == access.UserId && x.LeaderId == leaderId, ct);

    /// <summary>Unassigned leader: anyone who can assign. Assigned leader: must be able to assign on every active assignment.</summary>
    private async Task<bool> CanEditLeader(int leaderId, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        if (p.HasFullAccess) return true;
        var scopes = await db.LeaderAssignments.Where(x => x.LeaderId == leaderId && x.IsActive).Select(x => new { x.ScopeType, x.ScopeId }).ToListAsync(ct);
        if (scopes.Count == 0) return p.CanAssignLeaders;
        foreach (var s in scopes) if (!await access.CanAssignOnScopeAsync(s.ScopeType, s.ScopeId, ct)) return false;
        return true;
    }

    /// <summary>Fills ScopeNameAr/En on assignments with 3 small queries (instead of a join per row).</summary>
    private async Task<List<LeaderDto>> WithScopeNames(IReadOnlyList<LeaderDto> leaders, CancellationToken ct)
    {
        var all = leaders.SelectMany(l => l.Assignments).ToList();
        var gIds = all.Where(a => a.ScopeType == ScopeType.Group).Select(a => a.ScopeId).Distinct().ToList();
        var sIds = all.Where(a => a.ScopeType == ScopeType.Sector).Select(a => a.ScopeId).Distinct().ToList();
        var tIds = all.Where(a => a.ScopeType == ScopeType.Team).Select(a => a.ScopeId).Distinct().ToList();
        var g = await db.ScoutGroups.Where(x => gIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => (x.NameAr, x.NameEn), ct);
        var s = await db.Sectors.Where(x => sIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => (x.NameAr, x.NameEn), ct);
        var t = await db.Teams.Where(x => tIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => (x.NameAr, x.NameEn), ct);
        return leaders.Select(l => l with
        {
            Assignments = l.Assignments.Select(a =>
            {
                var dict = a.ScopeType switch { ScopeType.Group => g, ScopeType.Sector => s, _ => t };
                return dict.TryGetValue(a.ScopeId, out var n) ? a with { ScopeNameAr = n.NameAr, ScopeNameEn = n.NameEn } : a;
            }).ToList()
        }).ToList();
    }

    private Task<bool> ScopeExists(ScopeType type, int id, CancellationToken ct) => type switch
    {
        ScopeType.Group => db.ScoutGroups.AnyAsync(x => x.Id == id && x.IsActive, ct),
        ScopeType.Sector => db.Sectors.AnyAsync(x => x.Id == id && x.IsActive, ct),
        ScopeType.Team => db.Teams.AnyAsync(x => x.Id == id && x.IsActive, ct),
        _ => Task.FromResult(false)
    };
}
