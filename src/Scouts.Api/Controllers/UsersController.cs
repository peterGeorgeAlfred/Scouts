using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/users"), Authorize(Roles = AppRoles.SuperAdmin)]
public sealed class UsersController(AppDbContext db, UserManager<ApplicationUser> users, IConfiguration configuration) : ControllerBase
{
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        if (user.IsProtectedAccount || string.Equals(user.Email, configuration["Seed:SuperAdminEmail"], StringComparison.OrdinalIgnoreCase)) return Conflict("The protected super administrator account cannot be deleted.");
        var result = await users.DeleteAsync(user); return result.Succeeded ? NoContent() : BadRequest(result.Errors);
    }

    [HttpDelete("{id}/roles/{role}")]
    public async Task<IActionResult> RemoveRole(string id, string role)
    {
        var user = await users.FindByIdAsync(id); if (user is null) return NotFound();
        if ((user.IsProtectedAccount || string.Equals(user.Email, configuration["Seed:SuperAdminEmail"], StringComparison.OrdinalIgnoreCase)) && role == AppRoles.SuperAdmin)
            return Conflict("The SuperAdmin role cannot be removed from the protected account.");
        if (!AppRoles.All.Contains(role, StringComparer.Ordinal)) return BadRequest("Unknown role.");
        var result = await users.RemoveFromRoleAsync(user, role); return result.Succeeded ? NoContent() : BadRequest(result.Errors);
    }

    [HttpGet]
    public async Task<ActionResult<object>> Get(CancellationToken ct)
    {
        var data = await db.Users.AsNoTracking().OrderBy(x => x.Email).Select(x => new { x.Id, x.Email, x.DisplayName, x.LeaderId, x.MemberId, x.IsProtectedAccount, x.EmailConfirmed }).ToListAsync(ct);
        return Ok(data);
    }
}
