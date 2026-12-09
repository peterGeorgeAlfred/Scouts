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
}
