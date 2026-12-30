using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Scouts.Web.Data;

namespace Scouts.Web.Services.Audit;

/// <summary>
/// Builds AuditEntry rows from the EF change tracker (called by AppDbContext.SaveChangesAsync).
///  - Modified / Deleted: values captured BEFORE the save (original values are gone afterwards).
///  - Added: captured AFTER the save, when database-generated keys are known.
///  - Only real changes (old != new). Timestamps (CreatedAtUtc/UpdatedAtUtc) are noise and skipped.
///  - SECRETS ARE NEVER STORED: password hashes, security/concurrency stamps, tokens, failed-login counters.
///    Identity token rows (AspNetUserTokens / logins) are skipped entirely.
///  - User-role rows get the role name and user e-mail added, so "who got which role" is readable.
/// </summary>
public static class AuditCollector
{
    private static readonly HashSet<string> SkippedProperties = new(StringComparer.Ordinal)
    {
        "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "NormalizedEmail", "NormalizedUserName", "NormalizedName",
        "AccessFailedCount", "CreatedAtUtc", "UpdatedAtUtc"
    };
    private static readonly HashSet<Type> SkippedTypes = [typeof(AuditEntry), typeof(ActionLog), typeof(IdentityUserToken<string>), typeof(IdentityUserLogin<string>)];

    public sealed record Change(string F, string? O, string? N)
    {
        public string? Value() => N ?? O;
    }

    public sealed class Pending(EntityEntry entry, string action, List<Change> changes)
    {
        public EntityEntry Entry { get; } = entry;
        public string Action { get; } = action;
        public List<Change> Changes { get; } = changes;
    }

    /// <summary>Step 1, before SaveChanges: what is about to change.</summary>
    public static async Task<List<Pending>> CaptureAsync(AppDbContext db, CancellationToken ct)
    {
        var result = new List<Pending>();
        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            if (SkippedTypes.Contains(entry.Entity.GetType())) continue;
            switch (entry.State)
            {
                case EntityState.Added:
                    result.Add(new Pending(entry, "Created", [])); // values read after the save
                    break;
                case EntityState.Deleted:
                    result.Add(new Pending(entry, "Deleted", Scalars(entry).Select(p => new Change(p.Metadata.Name, Format(p.OriginalValue), null)).ToList()));
                    break;
                case EntityState.Modified:
                    var changes = Scalars(entry)
                        .Where(p => p.IsModified && !Equals(p.OriginalValue, p.CurrentValue))
                        .Select(p => new Change(p.Metadata.Name, Format(p.OriginalValue), Format(p.CurrentValue))).ToList();
                    if (changes.Count > 0) result.Add(new Pending(entry, "Updated", changes));
                    break;
            }
            if (entry.Entity is IdentityUserRole<string> ur && entry.State != EntityState.Modified) await AddUserRoleNamesAsync(db, ur, result[^1], entry.State == EntityState.Deleted, ct);
        }
        return result;
    }

    /// <summary>Step 2, after SaveChanges: turn the pending items into rows (keys of new rows are known now).</summary>
    public static List<AuditEntry> Build(List<Pending> pending, ClaimsPrincipal? user, string? traceId)
    {
        var now = DateTime.UtcNow;
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = user?.Identity?.IsAuthenticated == true ? user.Identity.Name : null;
        return pending.Select(p =>
        {
            var changes = p.Action == "Created"
                ? p.Changes.Concat(Scalars(p.Entry).Select(x => new Change(x.Metadata.Name, null, Format(x.CurrentValue)))).Where(c => c.N is not null || c.O is not null).ToList()
                : p.Changes;
            // User-role rows have no name of their own: label them "user@mail → Role" so they are readable and searchable by e-mail.
            var roleLabel = p.Entry.Entity is IdentityUserRole<string>
                ? $"{changes.FirstOrDefault(c => c.F == "User")?.Value()} → {changes.FirstOrDefault(c => c.F == "Role")?.Value()}"
                : null;
            return new AuditEntry
            {
                UtcTime = now, UserId = userId, UserEmail = email, Action = p.Action,
                EntityType = TypeName(p.Entry.Entity.GetType()),
                EntityId = string.Join(",", p.Entry.Properties.Where(x => x.Metadata.IsPrimaryKey()).Select(x => Format(x.CurrentValue ?? x.OriginalValue))),
                LabelAr = roleLabel ?? Label(p.Entry, "FullNameAr", "NameAr"),
                LabelEn = roleLabel ?? Label(p.Entry, "FullNameEn", "NameEn", "Email", "DisplayName", "Name"),
                Changes = JsonSerializer.Serialize(changes.Select(c => new { f = c.F, o = c.O, n = c.N })),
                TraceId = traceId
            };
        }).ToList();
    }

    /// <summary>Readable type names shown on the Audit page (translated there as Entity_{name}).</summary>
    public static string TypeName(Type type) => type switch
    {
        _ when type == typeof(ApplicationUser) => "User",
        _ when type == typeof(IdentityUserRole<string>) => "UserRole",
        _ when type == typeof(IdentityRole) => "Role",
        _ when type == typeof(IdentityUserClaim<string>) => "UserClaim",
        _ when type == typeof(IdentityRoleClaim<string>) => "RoleClaim",
        _ => type.Name
    };

    private static IEnumerable<PropertyEntry> Scalars(EntityEntry entry) =>
        entry.Properties.Where(p => !SkippedProperties.Contains(p.Metadata.Name) && !p.Metadata.Name.Contains("Password") && !p.Metadata.Name.Contains("Token"));

    private static async Task AddUserRoleNamesAsync(AppDbContext db, IdentityUserRole<string> ur, Pending pending, bool deleted, CancellationToken ct)
    {
        var role = await db.Roles.AsNoTracking().Where(r => r.Id == ur.RoleId).Select(r => r.Name).FirstOrDefaultAsync(ct);
        var email = await db.Users.AsNoTracking().Where(u => u.Id == ur.UserId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        // First in the list: the readable names matter more than the two technical ids.
        pending.Changes.Insert(0, deleted ? new Change("User", email, null) : new Change("User", null, email));
        pending.Changes.Insert(0, deleted ? new Change("Role", role, null) : new Change("Role", null, role));
    }

    private static string? Label(EntityEntry entry, params string[] names)
    {
        foreach (var name in names)
        {
            var p = entry.Properties.FirstOrDefault(x => x.Metadata.Name == name);
            if (p?.CurrentValue is string s && !string.IsNullOrWhiteSpace(s)) return Truncate(s, 200);
            if (p?.OriginalValue is string o && !string.IsNullOrWhiteSpace(o)) return Truncate(o, 200);
        }
        return null;
    }

    private static string? Format(object? value) => value switch
    {
        null => null,
        DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateTimeOffset d => d.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly t => t.ToString("HH:mm", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => Truncate(value.ToString() ?? "", 500)
    };

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
