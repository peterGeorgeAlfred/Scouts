using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Scouts.Shared;

namespace Scouts.Web.Data;

/// <summary>Startup: brings the schema up to date (EF migrations), then seeds roles, lookups and the protected SuperAdmin.</summary>
public sealed class DatabaseSeeder(AppDbContext db, UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles, IConfiguration configuration, ILogger<DatabaseSeeder> logger)
{
    public async Task SeedAsync()
    {
        await MigrateAsync();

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

    /// <summary>
    /// Applies pending EF migrations (Data/Migrations). New database: everything is created.
    /// Database created BEFORE migrations existed (EnsureCreated: all tables, no __EFMigrationsHistory): the first
    /// migration (InitialCreate = that same schema) is recorded as applied without running it, so only newer
    /// migrations run (e.g. AddAuditLog). Runs once; afterwards the history table exists.
    /// </summary>
    private async Task MigrateAsync()
    {
        var history = db.GetService<IHistoryRepository>();
        if (await db.Database.CanConnectAsync() && !await history.ExistsAsync() && await TableExistsAsync("AspNetUsers"))
        {
            var baseline = db.Database.GetMigrations().First();
            await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
            await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(baseline, ProductInfo.GetVersion())));
            logger.LogWarning("Existing database (created before migrations) was baselined at {Migration}.", baseline);
        }
        await db.Database.MigrateAsync();
    }

    private async Task<bool> TableExistsAsync(string table) =>
        await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = {0}", table).SingleAsync() > 0;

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
