using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Scouts.Shared;

namespace Scouts.Api.Data;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public int? LeaderId { get; set; }
    public int? MemberId { get; set; }
    public bool IsProtectedAccount { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Leader? Leader { get; set; }
    public Member? Member { get; set; }
}

public abstract class EntityBase
{
    public int Id { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAtUtc { get; set; }
}

public sealed class Gender : EntityBase { public string NameAr { get; set; } = string.Empty; public string NameEn { get; set; } = string.Empty; public int SortOrder { get; set; } }
public sealed class AcademicGrade : EntityBase { public string NameAr { get; set; } = string.Empty; public string NameEn { get; set; } = string.Empty; public int SortOrder { get; set; } public int? NextGradeId { get; set; } public AcademicGrade? NextGrade { get; set; } }
public sealed class LeadershipPosition : EntityBase { public string NameAr { get; set; } = string.Empty; public string NameEn { get; set; } = string.Empty; public string RoleName { get; set; } = string.Empty; public ScopeType ScopeType { get; set; } public int SortOrder { get; set; } }

public sealed class ScoutGroup : EntityBase
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Sector> Sectors { get; set; } = [];
}
public sealed class Sector : EntityBase
{
    public int GroupId { get; set; }
    public ScoutGroup Group { get; set; } = null!;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Color { get; set; } = "#2E7D32";
    public bool IsActive { get; set; } = true;
    public ICollection<Team> Teams { get; set; } = [];
}
public sealed class Team : EntityBase
{
    public int SectorId { get; set; }
    public Sector Sector { get; set; } = null!;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string Color { get; set; } = "#2E7D32";
    public int? DefaultGenderId { get; set; }
    public Gender? DefaultGender { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<TeamGrade> AllowedGrades { get; set; } = [];
    public ICollection<Member> Members { get; set; } = [];
}
public sealed class TeamGrade
{
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public int AcademicGradeId { get; set; }
    public AcademicGrade AcademicGrade { get; set; } = null!;
}

public sealed class Member : EntityBase
{
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public string FullNameAr { get; set; } = string.Empty;
    public string FullNameEn { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Address { get; set; }
    public DateOnly BirthDate { get; set; }
    public DateOnly JoinDate { get; set; }
    public int AcademicGradeId { get; set; }
    public AcademicGrade AcademicGrade { get; set; } = null!;
    public int GenderId { get; set; }
    public Gender Gender { get; set; } = null!;
    public string? GuardianName { get; set; }
    public string? GuardianMobile { get; set; }
    public string? EmergencyMobile { get; set; }
    public string? MedicalNotes { get; set; }
    public string? Notes { get; set; }
    public string? ProfileImagePath { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public ICollection<MemberGradeHistory> GradeHistory { get; set; } = [];
}

public sealed class Leader : EntityBase
{
    public string FullNameAr { get; set; } = string.Empty;
    public string FullNameEn { get; set; } = string.Empty;
    public string Mobile { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? NationalId { get; set; }
    public string? Address { get; set; }
    public DateOnly BirthDate { get; set; }
    public DateOnly JoinDate { get; set; }
    public int GenderId { get; set; }
    public Gender Gender { get; set; } = null!;
    public string? ProfileImagePath { get; set; }
    public string? BirthCertificatePath { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<LeaderAssignment> Assignments { get; set; } = [];
}
public sealed class LeaderAssignment : EntityBase
{
    public int LeaderId { get; set; }
    public Leader Leader { get; set; } = null!;
    public ScopeType ScopeType { get; set; }
    public int ScopeId { get; set; }
    public int LeadershipPositionId { get; set; }
    public LeadershipPosition LeadershipPosition { get; set; } = null!;
    public bool IsActive { get; set; } = true;
}

public sealed class Meeting : EntityBase
{
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public string ScoutLesson { get; set; } = string.Empty;
    public string ReligiousLesson { get; set; } = string.Empty;
    public string CulturalLesson { get; set; } = string.Empty;
    public decimal AmountCollected { get; set; }
    public int? CollectedByLeaderId { get; set; }
    public Leader? CollectedByLeader { get; set; }
    public string? Notes { get; set; }
    public ICollection<AttendanceRecord> Attendance { get; set; } = [];
}
public sealed class AttendanceRecord : EntityBase
{
    public int MeetingId { get; set; }
    public Meeting Meeting { get; set; } = null!;
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public AttendanceStatus Status { get; set; }
    public string? Notes { get; set; }
    public string RecordedByUserId { get; set; } = string.Empty;
    public ApplicationUser RecordedByUser { get; set; } = null!;
}

public sealed class BudgetTransaction : EntityBase
{
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public int LeaderId { get; set; }
    public Leader Leader { get; set; } = null!;
    public int? MeetingId { get; set; }
    public Meeting? Meeting { get; set; }
    public BudgetTransactionType Type { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string? Notes { get; set; }
}

public sealed class PromotionRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc { get; set; } = DateTime.UtcNow;
    public string ExecutedByUserId { get; set; } = string.Empty;
    public ApplicationUser ExecutedByUser { get; set; } = null!;
    public int PromotedCount { get; set; }
}
public sealed class MemberGradeHistory : EntityBase
{
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public int FromGradeId { get; set; }
    public AcademicGrade FromGrade { get; set; } = null!;
    public int ToGradeId { get; set; }
    public AcademicGrade ToGrade { get; set; } = null!;
    public int FromTeamId { get; set; }
    public Team FromTeam { get; set; } = null!;
    public int ToTeamId { get; set; }
    public Team ToTeam { get; set; } = null!;
    public Guid PromotionRunId { get; set; }
    public PromotionRun PromotionRun { get; set; } = null!;
    public DateTime PromotedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Schema changes = EF migrations (Data/Migrations), applied at startup by DatabaseSeeder (docs/ROADMAP "Migrations" done).
/// Every SaveChangesAsync also writes the AUDIT TRAIL (AuditEntry rows) - see the override at the bottom.
/// IHttpContextAccessor (optional) tells who made the change; no HttpContext = the system (seeding, background writer).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor? http = null, ILogger<AppDbContext>? logger = null) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<ActionLog> ActionLogs => Set<ActionLog>();
    public DbSet<Gender> Genders => Set<Gender>();
    public DbSet<AcademicGrade> AcademicGrades => Set<AcademicGrade>();
    public DbSet<LeadershipPosition> LeadershipPositions => Set<LeadershipPosition>();
    public DbSet<ScoutGroup> ScoutGroups => Set<ScoutGroup>();
    public DbSet<Sector> Sectors => Set<Sector>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamGrade> TeamGrades => Set<TeamGrade>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Leader> Leaders => Set<Leader>();
    public DbSet<LeaderAssignment> LeaderAssignments => Set<LeaderAssignment>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<BudgetTransaction> BudgetTransactions => Set<BudgetTransaction>();
    public DbSet<PromotionRun> PromotionRuns => Set<PromotionRun>();
    public DbSet<MemberGradeHistory> MemberGradeHistories => Set<MemberGradeHistory>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var appForeignKeys = builder.Model.GetEntityTypes()
        .Where(e => e.ClrType.Namespace?.StartsWith("Microsoft.AspNetCore.Identity") != true)
        .SelectMany(e => e.GetForeignKeys())
        .Where(fk => !fk.IsOwnership && fk.DeleteBehavior == DeleteBehavior.Cascade);

        foreach (var fk in appForeignKeys)
            fk.DeleteBehavior = DeleteBehavior.Restrict;

        // 2) Re-enable the one cascade that is safe and useful:
        //    deleting a meeting deletes its attendance records
        builder.Entity<AttendanceRecord>()
            .HasOne(a => a.Meeting)
            // Must point at Meeting.Attendance. A bare WithMany() makes EF add a 2nd shadow FK (MeetingId1)
            // and Meeting.Attendance counts are then always 0. (Old DBs keep an unused nullable MeetingId1 column - harmless.)
            .WithMany(m => m.Attendance)
            .HasForeignKey(a => a.MeetingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<AttendanceRecord>()
            .HasOne(a => a.Member)
            .WithMany()
            .HasForeignKey(a => a.MemberId)
            .OnDelete(DeleteBehavior.Restrict);


        builder.Entity<TeamGrade>().HasKey(x => new { x.TeamId, x.AcademicGradeId });
        builder.Entity<AttendanceRecord>().HasIndex(x => new { x.MeetingId, x.MemberId }).IsUnique();
        builder.Entity<LeaderAssignment>().HasIndex(x => new { x.LeaderId, x.ScopeType, x.ScopeId, x.LeadershipPositionId }).IsUnique();
        builder.Entity<PromotionRun>().HasIndex(x => x.AcademicYear).IsUnique(false);
        builder.Entity<MemberGradeHistory>().HasIndex(x => new { x.MemberId, x.PromotionRunId }).IsUnique();
        builder.Entity<ApplicationUser>().HasOne(x => x.Leader).WithOne().HasForeignKey<ApplicationUser>(x => x.LeaderId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ApplicationUser>().HasOne(x => x.Member).WithOne().HasForeignKey<ApplicationUser>(x => x.MemberId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AcademicGrade>().HasOne(x => x.NextGrade).WithMany().HasForeignKey(x => x.NextGradeId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Meeting>().Property(x => x.AmountCollected).HasPrecision(18, 2);
        builder.Entity<BudgetTransaction>().Property(x => x.Amount).HasPrecision(18, 2);
        builder.Entity<MemberGradeHistory>().HasOne(x => x.FromTeam).WithMany().HasForeignKey(x => x.FromTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MemberGradeHistory>().HasOne(x => x.ToTeam).WithMany().HasForeignKey(x => x.ToTeamId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MemberGradeHistory>().HasOne(x => x.FromGrade).WithMany().HasForeignKey(x => x.FromGradeId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<MemberGradeHistory>().HasOne(x => x.ToGrade).WithMany().HasForeignKey(x => x.ToGradeId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<BudgetTransaction>().HasOne(x => x.Meeting).WithMany().HasForeignKey(x => x.MeetingId).OnDelete(DeleteBehavior.NoAction);
        builder.Entity<AttendanceRecord>().HasOne(x => x.RecordedByUser).WithMany().HasForeignKey(x => x.RecordedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<PromotionRun>().HasOne(x => x.ExecutedByUser).WithMany().HasForeignKey(x => x.ExecutedByUserId).OnDelete(DeleteBehavior.Restrict);

        // Audit trail + action log (Super admin pages /audit and /activity). Indexes match the page filters.
        builder.Entity<AuditEntry>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450); e.Property(x => x.UserEmail).HasMaxLength(256);
            e.Property(x => x.Action).HasMaxLength(16); e.Property(x => x.EntityType).HasMaxLength(100); e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.LabelAr).HasMaxLength(210); e.Property(x => x.LabelEn).HasMaxLength(210); e.Property(x => x.TraceId).HasMaxLength(100);
            e.HasIndex(x => x.UtcTime); e.HasIndex(x => new { x.EntityType, x.EntityId }); e.HasIndex(x => x.UserId); e.HasIndex(x => x.TraceId);
        });
        builder.Entity<ActionLog>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450); e.Property(x => x.UserEmail).HasMaxLength(256);
            e.Property(x => x.Method).HasMaxLength(10); e.Property(x => x.Path).HasMaxLength(400); e.Property(x => x.Query).HasMaxLength(1000);
            e.Property(x => x.Area).HasMaxLength(100); e.Property(x => x.Operation).HasMaxLength(100);
            e.Property(x => x.Ip).HasMaxLength(64); e.Property(x => x.UserAgent).HasMaxLength(400); e.Property(x => x.TraceId).HasMaxLength(100);
            e.HasIndex(x => x.UtcTime); e.HasIndex(x => x.UserId); e.HasIndex(x => x.TraceId); e.HasIndex(x => x.StatusCode);
        });
    }

    private bool _writingAudit;

    /// <summary>
    /// Every save: stamps UpdatedAtUtc, then writes the audit trail.
    ///  1. capture what is about to change (old values),  2. save,  3. save the AuditEntry rows (new keys known now).
    /// If an outer transaction is open (e.g. MembersController create) the audit rows are part of it.
    /// Otherwise step 3 is a second save: if it fails the error is logged and the user's change stays saved
    /// (losing an audit row is better than failing a request that already changed data).
    /// Only the async overload is overridden: all app code and Identity use SaveChangesAsync.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<EntityBase>().Where(x => x.State == EntityState.Modified))
            entry.Entity.UpdatedAtUtc = DateTime.UtcNow;
        if (_writingAudit) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        var pending = await Services.Audit.AuditCollector.CaptureAsync(this, cancellationToken);
        var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (pending.Count == 0) return result;

        var context = http?.HttpContext;
        AuditEntries.AddRange(Services.Audit.AuditCollector.Build(pending, context?.User, context?.TraceIdentifier));
        _writingAudit = true;
        try { await base.SaveChangesAsync(true, cancellationToken); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            foreach (var e in ChangeTracker.Entries<AuditEntry>().Where(x => x.State == EntityState.Added).ToList()) e.State = EntityState.Detached;
            logger?.LogError(ex, "Writing the audit trail failed for {Count} change(s)", pending.Count);
        }
        finally { _writingAudit = false; }
        return result;
    }
}
