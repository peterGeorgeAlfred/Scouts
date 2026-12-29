# Permissions (who can do what)

Single source of truth: `src/Scouts.Api/Services/ScopeAccessService.cs`. The client copy (`PermissionsDto` via `GET api/auth/permissions`) is only for hiding buttons.

## The rule
A leader (or assistant) **assigned** to a scope can do *everything* inside that scope, immediately after being assigned (no re-login):

| Assigned to | Manages |
|---|---|
| Group (مجموعة) | the group, all its sectors, all their teams, members, meetings, attendance |
| Sector (قطاع) | the sector, all its teams, their members, meetings, attendance; create/delete teams in it |
| Team (فرقة) | the team (edit), its members (add/edit/delete), meetings, attendance |
| Admin (role) | everything above for ALL groups (create/delete groups too) – but no user/role management |
| SuperAdmin (role) | everything, plus the Users & Roles page (`/users`, `api/users`) |

Assigning other leaders needs a **Leader** position (not *Assistant*) that covers the target scope:
- Group leader → can assign group/sector/team leaders inside the group.
- Sector leader → can assign sector/team leaders inside the sector.
- Team leader → can assign team assistants/leaders on the team.

## How it is computed
`GetAsync()` loads the user's active assignments and **expands downwards**:
```
GroupIds   = groups directly assigned
SectorIds  = sectors directly assigned + all sectors of GroupIds
TeamIds    = teams directly assigned + all teams of SectorIds
Lead*Ids   = the same, but only from positions whose RoleName does not end with "Assistant"
```
Cached for the request (scoped service).

Promotions only suggest or move to target teams inside the user's scope, even when the sector holds other teams.

## Controller pattern
```csharp
[ApiController, Route("api/things"), Authorize]          // any signed-in user
public sealed class ThingsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ThingDto>>> Get([FromQuery] PagedQuery q, CancellationToken ct)
    {
        var p = await access.GetAsync(ct);
        var query = db.Things.Where(x => p.HasFullAccess || p.TeamIds.Contains(x.TeamId));   // ALWAYS filter by scope
        ...
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, ThingRequest r, CancellationToken ct)
    {
        var e = await db.Things.SingleOrDefaultAsync(x => x.Id == id, ct); if (e is null) return NotFound();
        if (!await access.CanAccessTeamAsync(e.TeamId, ct)) return Forbid();               // check the CURRENT owner
        if (r.TeamId != e.TeamId && !await access.CanAccessTeamAsync(r.TeamId, ct)) return Forbid(); // and the NEW owner when moving
        ...
    }
}
```
Helpers: `CanAccessTeamAsync`, `CanManageSectorAsync`, `CanManageGroupAsync`, `CanAssignOnScopeAsync`, `IsAnyLeaderAsync`, `GetAllowedTeamIdsAsync`.

## Why not roles?
Identity roles are still synced on assign/unassign (`LeadersController`) for information, but bearer tokens contain the roles from **login time**. `[Authorize(Roles=...)]` would block a newly assigned leader until they sign in again. Scope checks read the DB every request.

## Client side
- `PermissionService` caches the DTO; `MainLayout` loads it before rendering pages; it is reset on login/logout and after changing assignments.
- In pages use `P` (from `AppComponentBase`): `P.CanManageTeam(id)`, `P.CanCreateTeams`, `P.CanAssignLeaders`, …
- `NavMenu` shows items from permissions, not roles.

## SuperAdmin, Admin and the Users & Roles page
- `ScopeAccessService.GetAsync` reads the user's **roles and lockout from the database** on every request (not from the token):
  SuperAdmin or Admin → `HasFullAccess` (all teams); SuperAdmin only → `CanManageUsers`; locked/deleted account → nothing.
  So granting/removing a role or locking an account works on the user's very next request.
- `UsersController`, `AuditController`, `ActivityController` use `[Authorize(Policy = AppPolicies.SuperAdminOnly)]` (`Services/SuperAdminPolicy.cs`), which asks ScopeAccessService. Client: `P.CanManageUsers` shows the Users / Action log / Audit trail menu items.
  Don't use `[Authorize(Roles = "SuperAdmin")]` anymore – token roles are stale until the token expires.
- Roles editable on the page: `AppRoles.Manual` = SuperAdmin, Admin, Member. Leader roles (GroupLeader…) follow assignments – never edit them by hand.
- Safety rules (API + UI): the protected account (`Seed:SuperAdminEmail`) can't be deleted, locked, password-reset there or lose SuperAdmin;
  nobody can delete/lock themselves or remove their own SuperAdmin. Users with history (recorded attendance, ran promotions) can't be deleted → lock them.
- Lock = lockout until 9999 + new security stamp (refresh token dies). Reset password = SuperAdmin types a new one (12+ chars, upper, lower, digit, symbol).
