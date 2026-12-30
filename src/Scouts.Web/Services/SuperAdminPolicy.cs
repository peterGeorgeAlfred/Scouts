using Microsoft.AspNetCore.Authorization;

namespace Scouts.Web.Services;

/// <summary>
/// [Authorize(Policy = AppPolicies.SuperAdminOnly)] = SuperAdmin role only. Used by: UsersController (users &amp; roles),
/// AuditController (audit trail), ActivityController (action log).
/// Why a policy and not [Authorize(Roles = "SuperAdmin")]: role claims in a bearer token are frozen at sign-in, so
/// removing SuperAdmin from someone would not take effect until their token expired. This handler asks
/// ScopeAccessService, which reads roles (and lockout) from the database on every request.
/// </summary>
public static class AppPolicies
{
    public const string SuperAdminOnly = "SuperAdminOnly";
}

public sealed class SuperAdminRequirement : IAuthorizationRequirement;

public sealed class SuperAdminHandler(ScopeAccessService access) : AuthorizationHandler<SuperAdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, SuperAdminRequirement requirement)
    {
        if ((await access.GetAsync()).CanManageUsers) context.Succeed(requirement);
    }
}
