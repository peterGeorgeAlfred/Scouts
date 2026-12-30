using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;
using Scouts.Web.Services;
using Scouts.Shared;

namespace Scouts.Web.Controllers;

/// <summary>
/// Users &amp; Roles page - SUPERADMIN ONLY (policy SuperAdminOnly, checked against the DB on every request).
///  - Roles a SuperAdmin can give/remove: AppRoles.Manual (SuperAdmin, Admin, Member).
///    Leader roles (GroupLeader...) are NEVER changed here: they follow leader assignments (LeadersController).
///  - Safety rules (also enforced in the UI, but the API is the truth):
///    the protected account (IsProtectedAccount / Seed:SuperAdminEmail) can't be deleted, locked, have its password reset
///    here or lose SuperAdmin; nobody can delete or lock themselves or remove their own SuperAdmin role.
///  - Lock = lockout until year 9999 + new security stamp (refresh token dies -> signed out within the access token's
///    lifetime; ScopeAccessService already treats a locked user as having no access).
///  - Delete is refused (409) when the user recorded attendance or ran promotions (FK history): lock instead.
/// </summary>
[ApiController, Route("api/users"), Authorize(Policy = AppPolicies.SuperAdminOnly)]
public sealed class UsersController(AppDbContext db, UserManager<ApplicationUser> users, ScopeAccessService access, IConfiguration configuration) : ControllerBase
{
    private static readonly DateTimeOffset LockedForever = DateTimeOffset.MaxValue;

    /// <param name="role">Only users that have this role.</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> Get([FromQuery] PagedQuery q, [FromQuery] string? role, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(role))
            query = query.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
        if (q.Term is { } t)
            query = query.Where(u => (u.Email != null && u.Email.Contains(t)) || u.DisplayName.Contains(t)
                || (u.Leader != null && (u.Leader.FullNameAr.Contains(t) || u.Leader.FullNameEn.Contains(t)))
                || (u.Member != null && (u.Member.FullNameAr.Contains(t) || u.Member.FullNameEn.Contains(t))));
        var me = access.UserId;
        var protectedEmail = ProtectedEmail;
        var now = DateTimeOffset.UtcNow;
        return await query.OrderBy(u => u.Email)
            .Select(u => new UserDto(
                u.Id, u.Email ?? "",
                u.Leader != null ? u.Leader.FullNameAr : u.Member != null ? u.Member.FullNameAr : u.DisplayName,
                u.Leader != null ? u.Leader.FullNameEn : u.Member != null ? u.Member.FullNameEn : u.DisplayName,
                u.LeaderId != null ? "Leader" : u.MemberId != null ? "Member" : "Account",
                db.UserRoles.Where(ur => ur.UserId == u.Id).Join(db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name!).ToList(),
                u.IsProtectedAccount || u.NormalizedEmail == protectedEmail,
                u.Id == me,
                u.LockoutEnd != null && u.LockoutEnd > now ? u.LockoutEnd : null,
                u.CreatedAtUtc))
            .ToPagedAsync(q, ct);
    }

    /// <summary>Every role with its user count (role filter chips on the page). Small, fixed list: not paged.</summary>
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> Roles(CancellationToken ct)
    {
        var counts = await db.Roles.AsNoTracking()
            .Select(r => new { r.Name, Count = db.UserRoles.Count(ur => ur.RoleId == r.Id) })
            .ToDictionaryAsync(x => x.Name!, x => x.Count, ct);
        // AppRoles.All order (SuperAdmin, Admin, leaders..., Member) instead of alphabetical.
        return AppRoles.All.Select(name => new RoleDto(name, counts.GetValueOrDefault(name), AppRoles.Manual.Contains(name))).ToList();
    }

    /// <summary>Creates a sign-in account that is not a leader or member (e.g. an Admin).</summary>
    [HttpPost]
    public async Task<ActionResult<string>> Create(CreateUserRequest request, CancellationToken ct)
    {
        if (request.Roles.Except(AppRoles.Manual).Any()) return BadRequest("Only SuperAdmin, Admin and Member can be given here.");
        var email = request.Email.Trim();
        if (await users.FindByEmailAsync(email) is not null) return Conflict("An account with this email already exists.");
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = request.DisplayName.Trim() };
        var result = await users.CreateAsync(user, request.TemporaryPassword);
        if (!result.Succeeded) return BadRequest(result.Errors.Select(x => x.Description));
        if (request.Roles.Count > 0) await users.AddToRolesAsync(user, request.Roles.Distinct());
        return Created($"api/users/{user.Id}", user.Id);
    }

    /// <summary>Sets the user's MANUAL roles to exactly <see cref="UserRolesRequest.Roles"/>; leader roles are untouched.</summary>
    [HttpPut("{id}/roles")]
    public async Task<IActionResult> SetRoles(string id, UserRolesRequest request)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        var wanted = request.Roles.Distinct().ToList();
        if (wanted.Except(AppRoles.Manual).Any()) return BadRequest("Only SuperAdmin, Admin and Member can be given here.");
        var current = await users.GetRolesAsync(user);
        if (current.Contains(AppRoles.SuperAdmin) && !wanted.Contains(AppRoles.SuperAdmin))
        {
            if (IsProtected(user)) return BadRequest("The protected account must keep the SuperAdmin role.");
            if (user.Id == access.UserId) return BadRequest("You cannot remove your own SuperAdmin role.");
        }
        var remove = current.Where(r => AppRoles.Manual.Contains(r) && !wanted.Contains(r)).ToList();
        var add = wanted.Where(r => !current.Contains(r)).ToList();
        if (remove.Count > 0) { var r = await users.RemoveFromRolesAsync(user, remove); if (!r.Succeeded) return BadRequest(r.Errors.Select(x => x.Description)); }
        if (add.Count > 0) { var r = await users.AddToRolesAsync(user, add); if (!r.Succeeded) return BadRequest(r.Errors.Select(x => x.Description)); }
        return NoContent();
    }

    [HttpPost("{id}/lock")]
    public async Task<IActionResult> Lock(string id)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        if (IsProtected(user)) return BadRequest("The protected account cannot be locked.");
        if (user.Id == access.UserId) return BadRequest("You cannot lock your own account.");
        await users.SetLockoutEnabledAsync(user, true);
        await users.SetLockoutEndDateAsync(user, LockedForever);
        await users.UpdateSecurityStampAsync(user); // refresh token stops working
        return NoContent();
    }

    [HttpPost("{id}/unlock")]
    public async Task<IActionResult> Unlock(string id)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        return NoContent();
    }

    /// <summary>Sets a new password chosen by the SuperAdmin (same rules as sign-up: 12+ chars, upper, lower, digit, symbol).</summary>
    [HttpPost("{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest request)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        if (IsProtected(user)) return BadRequest("The protected account's password cannot be reset here.");
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, request.NewPassword); // also renews the security stamp
        return result.Succeeded ? NoContent() : BadRequest(result.Errors.Select(x => x.Description));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        if (IsProtected(user)) return BadRequest("The protected super administrator account cannot be deleted.");
        if (user.Id == access.UserId) return BadRequest("You cannot delete your own account.");
        if (await db.AttendanceRecords.AnyAsync(x => x.RecordedByUserId == id, ct) || await db.PromotionRuns.AnyAsync(x => x.ExecutedByUserId == id, ct))
            return Conflict("This user has recorded attendance or run promotions. Lock the account instead.");
        var result = await users.DeleteAsync(user);
        return result.Succeeded ? NoContent() : BadRequest(result.Errors.Select(x => x.Description));
    }

    private string? ProtectedEmail => configuration["Seed:SuperAdminEmail"]?.ToUpperInvariant();
    private bool IsProtected(ApplicationUser user) => user.IsProtectedAccount || (ProtectedEmail is { } e && user.NormalizedEmail == e);
}
