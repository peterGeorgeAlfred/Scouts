using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scouts.Shared;

namespace Scouts.Api.Data;

public sealed class DatabaseSeeder(AppDbContext db, UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles, IConfiguration configuration, ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync()
    {
        await db.Database.EnsureCreatedAsync();

        foreach (var role in AppRoles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        if (!await db.Genders.AnyAsync())
        {
            db.Genders.AddRange(
                new Gender { NameAr = "ذكر", NameEn = "Male", SortOrder = 1 },
                new Gender { NameAr = "أنثى", NameEn = "Female", SortOrder = 2 });
            await db.SaveChangesAsync();
        }

        if (!await db.AcademicGrades.AnyAsync())
        {
            var grades = new[]
            {
                ("الأول الابتدائي", "Primary 1"), ("الثاني الابتدائي", "Primary 2"), ("الثالث الابتدائي", "Primary 3"),
                ("الرابع الابتدائي", "Primary 4"), ("الخامس الابتدائي", "Primary 5"), ("السادس الابتدائي", "Primary 6"),
                ("الأول الإعدادي", "Preparatory 1"), ("الثاني الإعدادي", "Preparatory 2"), ("الثالث الإعدادي", "Preparatory 3"),
                ("الأول الثانوي", "Secondary 1"), ("الثاني الثانوي", "Secondary 2"), ("الثالث الثانوي", "Secondary 3"),
                ("الجامعة - السنة الأولى", "University 1"), ("الجامعة - السنة الثانية", "University 2"),
                ("الجامعة - السنة الثالثة", "University 3"), ("الجامعة - السنة الرابعة", "University 4"),
                ("الجامعة - السنة الخامسة", "University 5")
            };
            var entities = grades.Select((x, i) => new AcademicGrade { NameAr = x.Item1, NameEn = x.Item2, SortOrder = i + 1 }).ToList();
            db.AcademicGrades.AddRange(entities);
            await db.SaveChangesAsync();
            for (var i = 0; i < entities.Count - 1; i++) entities[i].NextGradeId = entities[i + 1].Id;
            await db.SaveChangesAsync();
        }

        if (!await db.LeadershipPositions.AnyAsync())
        {
            db.LeadershipPositions.AddRange(
                Position("قائد المجموعة", "Group Leader", AppRoles.GroupLeader, ScopeType.Group, 1),
                Position("مساعد قائد المجموعة", "Group Assistant", AppRoles.GroupAssistant, ScopeType.Group, 2),
                Position("قائد القطاع", "Sector Leader", AppRoles.SectorLeader, ScopeType.Sector, 3),
                Position("مساعد قائد القطاع", "Sector Assistant", AppRoles.SectorAssistant, ScopeType.Sector, 4),
                Position("قائد الفرقة", "Team Leader", AppRoles.TeamLeader, ScopeType.Team, 5),
                Position("مساعد قائد الفرقة", "Team Assistant", AppRoles.TeamAssistant, ScopeType.Team, 6));
            await db.SaveChangesAsync();
        }

        await SeedProtectedSuperAdminAsync();
    }

    private static LeadershipPosition Position(string ar, string en, string role, ScopeType scope, int order) =>
        new() { NameAr = ar, NameEn = en, RoleName = role, ScopeType = scope, SortOrder = order };

    private async Task SeedProtectedSuperAdminAsync()
    {
        var email = configuration["Seed:SuperAdminEmail"] ?? "pgalfred2014@hotmail.com";
        var password = configuration["Seed:SuperAdminPassword"];
        var user = await users.FindByEmailAsync(email);

        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Seed:SuperAdminPassword must be supplied through configuration or the Seed__SuperAdminPassword environment variable on first production startup.");

            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = "Protected Super Administrator",
                IsProtectedAccount = true,
                LockoutEnabled = false
            };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
            logger.LogWarning("The protected super administrator was created. Change the bootstrap password immediately.");
        }

        var changed = false;
        if (!user.IsProtectedAccount) { user.IsProtectedAccount = true; changed = true; }
        if (user.LockoutEnabled) { user.LockoutEnabled = false; changed = true; }
        if (!user.EmailConfirmed) { user.EmailConfirmed = true; changed = true; }
        if (changed) await users.UpdateAsync(user);
        if (!await users.IsInRoleAsync(user, AppRoles.SuperAdmin)) await users.AddToRoleAsync(user, AppRoles.SuperAdmin);
    }
}
