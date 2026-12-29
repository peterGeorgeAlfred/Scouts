using Microsoft.AspNetCore.Authorization;

namespace Scouts.Api.Services;

/// <summary>
/// [Authorize(Policy = AppPolicies.ManageUsers)] = SuperAdmin only (the Users &amp; Roles page, UsersController).
/// Why a policy and not [Authorize(Roles = "SuperAdmin")]: role claims in a bearer token are frozen at sign-in, so
/// removing SuperAdmin from someone would not take effect until their token expired. This handler asks
/// ScopeAccessService, which reads roles (and lockout) from the database on every request.
/// </summary>
public static class AppPolicies
{
    public const string ManageUsers = "ManageUsers";
}

public sealed class ManageUsersRequirement : IAuthorizationRequirement;

public sealed class ManageUsersHandler(ScopeAccessService access) : AuthorizationHandler<ManageUsersRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ManageUsersRequirement requirement)
    {
        if ((await access.GetAsync()).CanManageUsers) context.Succeed(requirement);
    }
}
