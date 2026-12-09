using System.ComponentModel.DataAnnotations;

namespace Scouts.Shared;

public static class AppRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string GroupLeader = "GroupLeader";
    public const string GroupAssistant = "GroupAssistant";
    public const string SectorLeader = "SectorLeader";
    public const string SectorAssistant = "SectorAssistant";
    public const string TeamLeader = "TeamLeader";
    public const string TeamAssistant = "TeamAssistant";
    public const string Member = "Member";
    public const string LeadershipRoles = "SuperAdmin,GroupLeader,GroupAssistant,SectorLeader,SectorAssistant,TeamLeader,TeamAssistant";
    public static readonly string[] All = [SuperAdmin, GroupLeader, GroupAssistant, SectorLeader, SectorAssistant, TeamLeader, TeamAssistant, Member];
}

public enum ScopeType { Group = 1, Sector = 2, Team = 3 }
public enum AttendanceStatus { Present = 1, Absent = 2, Excused = 3, Late = 4 }
public enum BudgetTransactionType { Income = 1, Expense = 2, TransferIn = 3, TransferOut = 4 }
public enum MemberStatus { Active = 1, Inactive = 2, Graduated = 3, Transferred = 4 }

public sealed record LookupDto(int Id, string NameAr, string NameEn, int SortOrder = 0);
public sealed record LookupsDto(IReadOnlyList<LookupDto> Genders, IReadOnlyList<LookupDto> AcademicGrades, IReadOnlyList<LookupDto> LeadershipPositions);
public sealed record GroupDto(int Id, string NameAr, string NameEn, string? Address, string? Phone, IReadOnlyList<SectorDto> Sectors);
public sealed record SectorDto(int Id, int GroupId, string NameAr, string NameEn, string Color, IReadOnlyList<TeamDto> Teams);
public sealed record TeamDto(int Id, int SectorId, string NameAr, string NameEn, string Color, int? DefaultGenderId, IReadOnlyList<int> GradeIds, int MemberCount = 0);
public sealed record StructureDto(IReadOnlyList<GroupDto> Groups);

public sealed class GroupRequest
{
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [MaxLength(300)] public string? Address { get; set; }
    [MaxLength(30)] public string? Phone { get; set; }
}
public sealed class SectorRequest
{
    [Range(1, int.MaxValue)] public int GroupId { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#2E7D32";
}
public sealed class TeamRequest
{
    [Range(1, int.MaxValue)] public int SectorId { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string NameEn { get; set; } = string.Empty;
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#2E7D32";
    public int? DefaultGenderId { get; set; }
    public List<int> GradeIds { get; set; } = [];
}

public sealed record MemberDto(int Id, int TeamId, string FullNameAr, string FullNameEn, string Mobile, DateOnly BirthDate, DateOnly JoinDate, int AcademicGradeId, string AcademicGradeAr, string AcademicGradeEn, int GenderId, string GenderAr, string GenderEn, MemberStatus Status, string? ProfileImageUrl, string? Address, string? GuardianName, string? GuardianMobile, string? Notes);
public sealed class MemberRequest
{
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    [Required, MaxLength(200)] public string FullNameAr { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string FullNameEn { get; set; } = string.Empty;
    [Required, Phone, MaxLength(30)] public string Mobile { get; set; } = string.Empty;
    [EmailAddress, MaxLength(200)] public string? Email { get; set; }
    [MinLength(12)] public string? TemporaryPassword { get; set; }
    [Required] public DateOnly BirthDate { get; set; }
    [Required] public DateOnly JoinDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [Range(1, int.MaxValue)] public int AcademicGradeId { get; set; }
    [Range(1, int.MaxValue)] public int GenderId { get; set; }
    [MaxLength(30)] public string? NationalId { get; set; }
    [MaxLength(400)] public string? Address { get; set; }
    [MaxLength(200)] public string? GuardianName { get; set; }
    [MaxLength(30)] public string? GuardianMobile { get; set; }
    [MaxLength(30)] public string? EmergencyMobile { get; set; }
    [MaxLength(1000)] public string? MedicalNotes { get; set; }
    [MaxLength(1000)] public string? Notes { get; set; }
    public MemberStatus Status { get; set; } = MemberStatus.Active;
}

public sealed record LeaderDto(int Id, string FullNameAr, string FullNameEn, string Mobile, string? Email, int GenderId, string? ProfileImageUrl, string? BirthCertificateUrl, IReadOnlyList<LeaderAssignmentDto> Assignments);
public sealed record LeaderAssignmentDto(int Id, ScopeType ScopeType, int ScopeId, int LeadershipPositionId, string PositionAr, string PositionEn, string RoleName);
public sealed class LeaderRequest
{
    [Required, MaxLength(200)] public string FullNameAr { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string FullNameEn { get; set; } = string.Empty;
    [Required, Phone, MaxLength(30)] public string Mobile { get; set; } = string.Empty;
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = string.Empty;
    [Required] public DateOnly BirthDate { get; set; }
    public DateOnly JoinDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    [Range(1, int.MaxValue)] public int GenderId { get; set; }
    [MaxLength(30)] public string? NationalId { get; set; }
    [MaxLength(400)] public string? Address { get; set; }
    [MinLength(12)] public string? TemporaryPassword { get; set; }
}
public sealed class LeaderAssignmentRequest
{
    [Range(1, int.MaxValue)] public int LeaderId { get; set; }
    public ScopeType ScopeType { get; set; }
    [Range(1, int.MaxValue)] public int ScopeId { get; set; }
    [Range(1, int.MaxValue)] public int LeadershipPositionId { get; set; }
}

public sealed record MeetingDto(int Id, int TeamId, string TeamNameAr, string TeamNameEn, DateOnly Date, TimeOnly StartTime, string ScoutLesson, string ReligiousLesson, string CulturalLesson, decimal AmountCollected, int? CollectedByLeaderId, string? Notes, int PresentCount, int AbsentCount, int ExcusedCount, int LateCount);
public sealed class MeetingRequest
{
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    [Required] public DateOnly Date { get; set; }
    [Required] public TimeOnly StartTime { get; set; } = new(18, 0);
    [Required, MaxLength(500)] public string ScoutLesson { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string ReligiousLesson { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string CulturalLesson { get; set; } = string.Empty;
    [Range(0, 999999999)] public decimal AmountCollected { get; set; }
    public int? CollectedByLeaderId { get; set; }
    [MaxLength(2000)] public string? Notes { get; set; }
}
public sealed record AttendanceDto(int MemberId, string MemberNameAr, string MemberNameEn, AttendanceStatus Status, string? Notes);
public sealed class AttendanceRequest
{
    [Range(1, int.MaxValue)] public int MemberId { get; set; }
    public AttendanceStatus Status { get; set; }
    [MaxLength(500)] public string? Notes { get; set; }
}

public sealed record PromotionPreviewDto(int MemberId, string MemberNameAr, string MemberNameEn, int CurrentGradeId, string CurrentGradeAr, string CurrentGradeEn, int? NextGradeId, string? NextGradeAr, string? NextGradeEn, int CurrentTeamId, int? SuggestedTeamId, bool CanPromote);
public sealed class PromotionRunRequest
{
    [Required, RegularExpression("^[0-9]{4}/[0-9]{4}$")] public string AcademicYear { get; set; } = string.Empty;
    public int? GroupId { get; set; }
    public int? SectorId { get; set; }
    public int? TeamId { get; set; }
    public List<int> MemberIds { get; set; } = [];
}
public sealed record PromotionResultDto(Guid RunId, int PromotedCount, int SkippedCount);

public sealed record TeamDashboardDto(int TeamId, string NameAr, string NameEn, string Color, int MemberCount, int MeetingCount, decimal AttendanceRate, decimal AbsenceRate, decimal CollectedAmount);
public sealed record LeaderBudgetDto(int LeaderId, string LeaderNameAr, string LeaderNameEn, decimal Balance, decimal PercentageOfTotal);
public sealed record DashboardDto(int GroupCount, int SectorCount, int TeamCount, int ActiveMemberCount, int LeaderCount, decimal OverallAttendanceRate, decimal TotalBudget, IReadOnlyList<TeamDashboardDto> Teams, IReadOnlyList<LeaderBudgetDto> LeaderBudgets, IReadOnlyList<MemberDto> FrequentlyAbsentMembers);

public sealed record LoginRequest(string Email, string Password);
public sealed record LoginResponse(string AccessToken, string RefreshToken, int ExpiresIn);
public sealed record CurrentUserDto(string Id, string Email, string DisplayName, IReadOnlyList<string> Roles);
public sealed record CurrentProfileDto(string AccountType, int ProfileId, string FullNameAr, string FullNameEn, string Mobile, string? Email, string? ProfileImageUrl, string? BirthCertificateUrl);
