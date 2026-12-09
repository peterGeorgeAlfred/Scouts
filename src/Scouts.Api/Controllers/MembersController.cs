using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

/// <summary>Members CRUD. Any leader/assistant whose scope contains the member's team can do everything here.</summary>
[ApiController, Route("api/members"), Authorize]
public sealed class MembersController(AppDbContext db, ScopeAccessService access, FileStorageService files, UserManager<ApplicationUser> users) : ControllerBase
{
    /// <param name="status">null = all statuses.</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<MemberDto>>> Get([FromQuery] PagedQuery q, [FromQuery] int? teamId, [FromQuery] MemberStatus? status, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        if (teamId.HasValue && !allowed.Contains(teamId.Value)) return Forbid();
        var query = db.Members.AsNoTracking().Where(x => allowed.Contains(x.TeamId));
        if (teamId.HasValue) query = query.Where(x => x.TeamId == teamId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status);
        if (q.Term is { } t) query = query.Where(x => x.FullNameAr.Contains(t) || x.FullNameEn.Contains(t) || x.Mobile.Contains(t) || (x.NationalId != null && x.NationalId.Contains(t)));
        return await query.OrderBy(x => x.FullNameEn).Select(Mappings.Member).ToPagedAsync(q, ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MemberDto>> GetById(int id, CancellationToken ct)
    {
        var member = await db.Members.AsNoTracking().Where(x => x.Id == id).Select(Mappings.Member).SingleOrDefaultAsync(ct);
        if (member is null) return NotFound();
        return await access.CanAccessTeamAsync(member.TeamId, ct) ? member : Forbid();
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(MemberRequest request, CancellationToken ct)
    {
        if (!await access.CanAccessTeamAsync(request.TeamId, ct)) return Forbid();
        var validation = await ValidateReferences(request, ct); if (validation is not null) return BadRequest(validation);
        if (string.IsNullOrWhiteSpace(request.Email) != string.IsNullOrWhiteSpace(request.TemporaryPassword)) return BadRequest("Email and temporary password must be supplied together to create a member account.");
        if (!string.IsNullOrWhiteSpace(request.Email) && await users.FindByEmailAsync(request.Email) is not null) return Conflict("An account with this email already exists.");
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<ActionResult<int>>(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var entity = new Member(); Apply(entity, request);
            db.Members.Add(entity); await db.SaveChangesAsync(ct);
            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                var user = new ApplicationUser { UserName = request.Email.Trim(), Email = request.Email.Trim(), EmailConfirmed = true, PhoneNumber = request.Mobile.Trim(), DisplayName = request.FullNameEn.Trim(), MemberId = entity.Id };
                var result = await users.CreateAsync(user, request.TemporaryPassword!);
                if (!result.Succeeded) { await transaction.RollbackAsync(ct); return BadRequest(result.Errors.Select(x => x.Description)); }
                await users.AddToRoleAsync(user, AppRoles.Member);
            }
            await transaction.CommitAsync(ct);
            return Created($"api/members/{entity.Id}", entity.Id);
        });
    }

    /// <summary>Email/TemporaryPassword are ignored on update (account is created only on Create).</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, MemberRequest request, CancellationToken ct)
    {
        var entity = await db.Members.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return NotFound();
        if (!await access.CanAccessTeamAsync(entity.TeamId, ct) || !await access.CanAccessTeamAsync(request.TeamId, ct)) return Forbid();
        var validation = await ValidateReferences(request, ct); if (validation is not null) return BadRequest(validation);
        var email = entity.Email;
        Apply(entity, request);
        entity.Email = string.IsNullOrWhiteSpace(request.Email) ? email : request.Email.Trim();
        await db.SaveChangesAsync(ct); return NoContent();
    }

    /// <summary>
    /// Hard delete when the member has no history. If attendance or promotion history exists the member is
    /// archived instead (Status = Inactive) so reports stay correct. Returns 200 + "archived" in that case.
    /// </summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await db.Members.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return NotFound();
        if (!await access.CanAccessTeamAsync(entity.TeamId, ct)) return Forbid();
        var hasHistory = await db.AttendanceRecords.AnyAsync(x => x.MemberId == id, ct) || await db.MemberGradeHistories.AnyAsync(x => x.MemberId == id, ct)
                         || await db.Users.AnyAsync(x => x.MemberId == id, ct);
        if (hasHistory)
        {
            entity.Status = MemberStatus.Inactive; await db.SaveChangesAsync(ct);
            return Ok("archived");
        }
        db.Members.Remove(entity); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/profile-image")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<string>> UploadProfileImage(int id, IFormFile file, CancellationToken ct)
    {
        var entity = await db.Members.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return NotFound();
        if (!await access.CanAccessTeamAsync(entity.TeamId, ct)) return Forbid();
        try { entity.ProfileImagePath = await files.SaveAsync(file, "members", true, ct); await db.SaveChangesAsync(ct); return entity.ProfileImagePath; }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    private async Task<string?> ValidateReferences(MemberRequest request, CancellationToken ct)
    {
        if (!await db.Teams.AnyAsync(x => x.Id == request.TeamId && x.IsActive, ct)) return "Team not found.";
        if (!await db.AcademicGrades.AnyAsync(x => x.Id == request.AcademicGradeId, ct)) return "Academic grade not found.";
        if (!await db.Genders.AnyAsync(x => x.Id == request.GenderId, ct)) return "Gender not found.";
        var hasRestrictions = await db.TeamGrades.AnyAsync(x => x.TeamId == request.TeamId, ct);
        if (hasRestrictions && !await db.TeamGrades.AnyAsync(x => x.TeamId == request.TeamId && x.AcademicGradeId == request.AcademicGradeId, ct)) return "The selected grade is not allowed for this team.";
        return null;
    }
    private static void Apply(Member x, MemberRequest r)
    {
        x.TeamId = r.TeamId; x.FullNameAr = r.FullNameAr.Trim(); x.FullNameEn = r.FullNameEn.Trim(); x.Mobile = r.Mobile.Trim(); x.Email = r.Email?.Trim();
        x.BirthDate = r.BirthDate; x.JoinDate = r.JoinDate; x.AcademicGradeId = r.AcademicGradeId; x.GenderId = r.GenderId; x.NationalId = r.NationalId?.Trim();
        x.Address = r.Address?.Trim(); x.GuardianName = r.GuardianName?.Trim(); x.GuardianMobile = r.GuardianMobile?.Trim(); x.EmergencyMobile = r.EmergencyMobile?.Trim();
        x.MedicalNotes = r.MedicalNotes?.Trim(); x.Notes = r.Notes?.Trim(); x.Status = r.Status;
    }
}
