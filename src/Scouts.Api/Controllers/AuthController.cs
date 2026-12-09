using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/auth"), Authorize]
public sealed class AuthController(UserManager<ApplicationUser> users, AppDbContext db, FileStorageService files, ScopeAccessService access) : ControllerBase
{
    /// <summary>What the current user can manage. Client caches it (PermissionService) to show/hide menu items and buttons.</summary>
    [HttpGet("permissions")]
    public async Task<ActionResult<PermissionsDto>> Permissions(CancellationToken ct) => await access.GetAsync(ct);

    [HttpGet("me")]
    public async Task<ActionResult<CurrentUserDto>> Me()
    {
        var user = await users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var roles = await users.GetRolesAsync(user);
        return new CurrentUserDto(user.Id, user.Email ?? string.Empty, string.IsNullOrWhiteSpace(user.DisplayName) ? user.Email ?? string.Empty : user.DisplayName, roles.ToList());
    }

    [HttpGet("profile")]
    public async Task<ActionResult<CurrentProfileDto>> Profile(CancellationToken ct)
    {
        var user = await users.GetUserAsync(User); if (user is null) return Unauthorized();
        if (user.LeaderId.HasValue)
        {
            var leader = await db.Leaders.AsNoTracking().SingleAsync(x => x.Id == user.LeaderId, ct);
            return new CurrentProfileDto("Leader", leader.Id, leader.FullNameAr, leader.FullNameEn, leader.Mobile, leader.Email, leader.ProfileImagePath, leader.BirthCertificatePath);
        }
        if (user.MemberId.HasValue)
        {
            var member = await db.Members.AsNoTracking().SingleAsync(x => x.Id == user.MemberId, ct);
            return new CurrentProfileDto("Member", member.Id, member.FullNameAr, member.FullNameEn, member.Mobile, member.Email, member.ProfileImagePath, null);
        }
        return new CurrentProfileDto("Administrator", 0, user.DisplayName, user.DisplayName, user.PhoneNumber ?? string.Empty, user.Email, null, null);
    }

    [HttpPost("profile/image")]
    public async Task<ActionResult<string>> UploadOwnImage(IFormFile file, CancellationToken ct) => await SaveOwnFile(file, false, ct);

    [HttpPost("profile/birth-certificate")]
    public async Task<ActionResult<string>> UploadOwnBirthCertificate(IFormFile file, CancellationToken ct) => await SaveOwnFile(file, true, ct);

    private async Task<ActionResult<string>> SaveOwnFile(IFormFile file, bool certificate, CancellationToken ct)
    {
        var user = await users.GetUserAsync(User); if (user is null) return Unauthorized();
        try
        {
            if (user.LeaderId.HasValue)
            {
                var leader = await db.Leaders.SingleAsync(x => x.Id == user.LeaderId, ct);
                var path = await files.SaveAsync(file, certificate ? "birth-certificates" : "leaders", !certificate, ct);
                if (certificate) leader.BirthCertificatePath = path; else leader.ProfileImagePath = path;
                await db.SaveChangesAsync(ct); return path;
            }
            if (certificate) return BadRequest("Birth-certificate upload is available to leaders only.");
            if (user.MemberId.HasValue)
            {
                var member = await db.Members.SingleAsync(x => x.Id == user.MemberId, ct);
                member.ProfileImagePath = await files.SaveAsync(file, "members", true, ct);
                await db.SaveChangesAsync(ct); return member.ProfileImagePath;
            }
            return BadRequest("This administrator account is not linked to a leader or member profile.");
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }
}
