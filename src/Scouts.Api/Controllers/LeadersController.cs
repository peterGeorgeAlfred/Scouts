using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/leaders"), Authorize(Roles = AppRoles.LeadershipRoles)]
public sealed class LeadersController(AppDbContext db, ScopeAccessService access, FileStorageService files, UserManager<ApplicationUser> users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaderDto>>> Get(CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        var allowedSectors = await db.Teams.Where(x => allowed.Contains(x.Id)).Select(x => x.SectorId).Distinct().ToListAsync(ct);
        var allowedGroups = await db.Sectors.Where(x => allowedSectors.Contains(x.Id)).Select(x => x.GroupId).Distinct().ToListAsync(ct);
        var query = db.Leaders.AsNoTracking().Where(x => access.IsSuperAdmin || x.Assignments.Any(a => a.IsActive &&
            (a.ScopeType == ScopeType.Team && allowed.Contains(a.ScopeId) || a.ScopeType == ScopeType.Sector && allowedSectors.Contains(a.ScopeId) || a.ScopeType == ScopeType.Group && allowedGroups.Contains(a.ScopeId))));
        return await query.OrderBy(x => x.FullNameEn).Select(x => new LeaderDto(x.Id, x.FullNameAr, x.FullNameEn, x.Mobile, x.Email, x.GenderId, x.ProfileImagePath, x.BirthCertificatePath,
            x.Assignments.Where(a => a.IsActive).Select(a => new LeaderAssignmentDto(a.Id, a.ScopeType, a.ScopeId, a.LeadershipPositionId, a.LeadershipPosition.NameAr, a.LeadershipPosition.NameEn, a.LeadershipPosition.RoleName)).ToList())).ToListAsync(ct);
    }

    [HttpPost, Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.GroupLeader)]
    public async Task<ActionResult<int>> Create(LeaderRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.TemporaryPassword)) return BadRequest("A temporary password of at least 12 characters is required.");
        if (await users.FindByEmailAsync(request.Email) is not null) return Conflict("An account with this email already exists.");
        if (!await db.Genders.AnyAsync(x => x.Id == request.GenderId, ct)) return BadRequest("Gender not found.");
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<int>>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var leader = new Leader { FullNameAr = request.FullNameAr.Trim(), FullNameEn = request.FullNameEn.Trim(), Mobile = request.Mobile.Trim(), Email = request.Email.Trim(), BirthDate = request.BirthDate, JoinDate = request.JoinDate, GenderId = request.GenderId, NationalId = request.NationalId?.Trim(), Address = request.Address?.Trim() };
            db.Leaders.Add(leader); await db.SaveChangesAsync(ct);
            var user = new ApplicationUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), EmailConfirmed = true, PhoneNumber = request.Mobile.Trim(), DisplayName = request.FullNameEn.Trim(), LeaderId = leader.Id };
            var result = await users.CreateAsync(user, request.TemporaryPassword);
            if (!result.Succeeded) { await transaction.RollbackAsync(ct); return BadRequest(result.Errors.Select(x => x.Description)); }
            await transaction.CommitAsync(ct);
            return Created($"api/leaders/{leader.Id}", leader.Id);
        });
    }

    [HttpPost("assignments"), Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.GroupLeader)]
    public async Task<ActionResult<int>> Assign(LeaderAssignmentRequest request, CancellationToken ct)
    {
        var leader = await db.Leaders.SingleOrDefaultAsync(x => x.Id == request.LeaderId && x.IsActive, ct);
        var position = await db.LeadershipPositions.SingleOrDefaultAsync(x => x.Id == request.LeadershipPositionId, ct);
        if (leader is null || position is null) return BadRequest("Leader or position not found.");
        if (position.ScopeType != request.ScopeType) return BadRequest("The leadership position does not match the selected scope type.");
        if (!await ScopeExists(request.ScopeType, request.ScopeId, ct)) return BadRequest("Scope not found.");
        if (!access.IsSuperAdmin && !await CanManageScope(request.ScopeType, request.ScopeId, ct)) return Forbid();
        var existing = await db.LeaderAssignments.SingleOrDefaultAsync(x => x.LeaderId == request.LeaderId && x.ScopeType == request.ScopeType && x.ScopeId == request.ScopeId && x.LeadershipPositionId == request.LeadershipPositionId, ct);
        if (existing is not null) { existing.IsActive = true; await db.SaveChangesAsync(ct); return existing.Id; }
        var assignment = new LeaderAssignment { LeaderId = request.LeaderId, ScopeType = request.ScopeType, ScopeId = request.ScopeId, LeadershipPositionId = request.LeadershipPositionId };
        db.LeaderAssignments.Add(assignment); await db.SaveChangesAsync(ct);
        var user = await db.Users.SingleAsync(x => x.LeaderId == leader.Id, ct);
        if (!await users.IsInRoleAsync(user, position.RoleName)) await users.AddToRoleAsync(user, position.RoleName);
        return Created($"api/leaders/assignments/{assignment.Id}", assignment.Id);
    }

    [HttpDelete("assignments/{id:int}"), Authorize(Roles = AppRoles.SuperAdmin + "," + AppRoles.GroupLeader)]
    public async Task<IActionResult> RemoveAssignment(int id, CancellationToken ct)
    {
        var assignment = await db.LeaderAssignments.Include(x => x.LeadershipPosition).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (assignment is null) return NotFound();
        if (!access.IsSuperAdmin && !await CanManageScope(assignment.ScopeType, assignment.ScopeId, ct)) return Forbid();
        assignment.IsActive = false; await db.SaveChangesAsync(ct);
        var hasAnother = await db.LeaderAssignments.AnyAsync(x => x.LeaderId == assignment.LeaderId && x.IsActive && x.LeadershipPosition.RoleName == assignment.LeadershipPosition.RoleName, ct);
        if (!hasAnother)
        {
            var user = await db.Users.SingleAsync(x => x.LeaderId == assignment.LeaderId, ct);
            await users.RemoveFromRoleAsync(user, assignment.LeadershipPosition.RoleName);
        }
        return NoContent();
    }

    [HttpPost("{id:int}/profile-image")]
    public async Task<ActionResult<string>> UploadProfileImage(int id, IFormFile file, CancellationToken ct) => await Upload(id, file, true, "leaders", ct);

    [HttpPost("{id:int}/birth-certificate")]
    public async Task<ActionResult<string>> UploadBirthCertificate(int id, IFormFile file, CancellationToken ct) => await Upload(id, file, false, "birth-certificates", ct);

    private async Task<ActionResult<string>> Upload(int id, IFormFile file, bool imageOnly, string category, CancellationToken ct)
    {
        var leader = await db.Leaders.SingleOrDefaultAsync(x => x.Id == id, ct); if (leader is null) return NotFound();
        var ownUser = await db.Users.AnyAsync(x => x.Id == access.UserId && x.LeaderId == id, ct);
        if (!ownUser && !access.IsSuperAdmin && !User.IsInRole(AppRoles.GroupLeader)) return Forbid();
        try
        {
            var path = await files.SaveAsync(file, category, imageOnly, ct);
            if (imageOnly) leader.ProfileImagePath = path; else leader.BirthCertificatePath = path;
            await db.SaveChangesAsync(ct); return path;
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    private Task<bool> ScopeExists(ScopeType type, int id, CancellationToken ct) => type switch
    {
        ScopeType.Group => db.ScoutGroups.AnyAsync(x => x.Id == id && x.IsActive, ct),
        ScopeType.Sector => db.Sectors.AnyAsync(x => x.Id == id && x.IsActive, ct),
        ScopeType.Team => db.Teams.AnyAsync(x => x.Id == id && x.IsActive, ct),
        _ => Task.FromResult(false)
    };
    private async Task<bool> CanManageScope(ScopeType type, int id, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        return type switch
        {
            ScopeType.Team => allowed.Contains(id),
            ScopeType.Sector => await db.Teams.AnyAsync(x => x.SectorId == id && allowed.Contains(x.Id), ct),
            ScopeType.Group => await db.Teams.AnyAsync(x => x.Sector.GroupId == id && allowed.Contains(x.Id), ct),
            _ => false
        };
    }
}
