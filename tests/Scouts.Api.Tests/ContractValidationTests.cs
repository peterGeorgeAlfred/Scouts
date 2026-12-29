using Xunit;
using System.ComponentModel.DataAnnotations;
using Scouts.Shared;

namespace Scouts.Api.Tests;

public sealed class ContractValidationTests
{
    [Fact]
    public void TeamRequest_RejectsInvalidColor()
    {
        var request = new TeamRequest { SectorId = 1, NameAr = "Team", NameEn = "Team", Color = "green" };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), results, true));
    }

    [Fact]
    public void PromotionRun_RequiresOrderedAcademicYearFormat()
    {
        var request = new PromotionRunRequest { AcademicYear = "2026", MemberIds = [1] };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), results, true));
    }

    [Fact]
    public void ProtectedRoles_ContainSuperAdmin()
    {
        Assert.Contains(AppRoles.SuperAdmin, AppRoles.All);
        Assert.DoesNotContain(AppRoles.Member, AppRoles.LeadershipRoles.Split(','));
    }

    [Fact]
    public void AdminRole_IsSeededAndAssignable_LeaderRolesAreNotManual()
    {
        Assert.Contains(AppRoles.Admin, AppRoles.All);          // DatabaseSeeder creates every role in All
        Assert.Contains(AppRoles.Admin, AppRoles.Manual);       // the Users page may give it
        Assert.All(AppRoles.Manual, r => Assert.Contains(r, AppRoles.All));
        Assert.DoesNotContain(AppRoles.TeamLeader, AppRoles.Manual); // leader roles follow assignments only
    }

    [Fact]
    public void FullAccess_ManagesEverything_ButOnlyCanManageUsersWhenSet()
    {
        var admin = new PermissionsDto(true, [], [], [], [], [], []);
        Assert.True(admin.CanManageGroup(42) && admin.CanCreateTeams && admin.CanAssignLeaders);
        Assert.False(admin.CanManageUsers);
        Assert.False(PermissionsDto.None.CanManageUsers || PermissionsDto.None.HasFullAccess);
    }
}
