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

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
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
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<EntityBase>().Where(x => x.State == EntityState.Modified))
            entry.Entity.UpdatedAtUtc = DateTime.UtcNow;
        return base.SaveChangesAsync(cancellationToken);
    }
}
