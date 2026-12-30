using System.ComponentModel.DataAnnotations;

namespace Scouts.Shared;

/// <summary>
/// Identity role names (seeded by DatabaseSeeder from <see cref="All"/>).
///  - SuperAdmin: everything, incl. the Users &amp; Roles page.   - Admin: all data, NO user/role management.
///  - Member: a scout member's own sign-in.
///  - *Leader / *Assistant: synced AUTOMATICALLY from leader assignments (LeadersController). They are informative only:
///    access comes from assignments (ScopeAccessService), so they are never edited by hand (<see cref="Manual"/>).
/// </summary>
public static class AppRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string GroupLeader = "GroupLeader";
    public const string GroupAssistant = "GroupAssistant";
    public const string SectorLeader = "SectorLeader";
    public const string SectorAssistant = "SectorAssistant";
    public const string TeamLeader = "TeamLeader";
    public const string TeamAssistant = "TeamAssistant";
    public const string Member = "Member";
    public const string LeadershipRoles = "SuperAdmin,GroupLeader,GroupAssistant,SectorLeader,SectorAssistant,TeamLeader,TeamAssistant";
    public static readonly string[] All = [SuperAdmin, Admin, GroupLeader, GroupAssistant, SectorLeader, SectorAssistant, TeamLeader, TeamAssistant, Member];
    /// <summary>Roles a SuperAdmin may give/remove on the Users page. The others follow leader assignments.</summary>
    public static readonly string[] Manual = [SuperAdmin, Admin, Member];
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

public sealed record MemberDto(int Id, int TeamId, string FullNameAr, string FullNameEn, string Mobile, DateOnly BirthDate, DateOnly JoinDate, int AcademicGradeId, string AcademicGradeAr, string AcademicGradeEn, int GenderId, string GenderAr, string GenderEn, MemberStatus Status, string? ProfileImageUrl, string? Address, string? GuardianName, string? GuardianMobile, string? Notes,
    string TeamNameAr = "", string TeamNameEn = "", string? Email = null, string? NationalId = null, string? EmergencyMobile = null, string? MedicalNotes = null);
// NOTE: MemberDto is built in ONE place only: Scouts.Web/Services/Mappings.cs. Add new fields there too.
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

public sealed record LeaderDto(int Id, string FullNameAr, string FullNameEn, string Mobile, string? Email, int GenderId, string? ProfileImageUrl, string? BirthCertificateUrl, IReadOnlyList<LeaderAssignmentDto> Assignments,
    DateOnly BirthDate, DateOnly JoinDate, string? NationalId, string? Address);
// ScopeNameAr/En = name of the group/sector/team the assignment points to (filled by the API).
public sealed record LeaderAssignmentDto(int Id, ScopeType ScopeType, int ScopeId, int LeadershipPositionId, string PositionAr, string PositionEn, string RoleName, string ScopeNameAr = "", string ScopeNameEn = "");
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

// ---------------------------------------------------------------------------
// Paging / search (used by every list page). Page is 1-based.
// API: bind with [FromQuery] PagedQuery q. Client: ApiClient.GetPagedAsync.
// ---------------------------------------------------------------------------
public sealed class PagedQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Search { get; set; }
    public int Skip => (Math.Max(1, Page) - 1) * Take;
    public int Take => Math.Clamp(PageSize, 1, 200);
    public string? Term => string.IsNullOrWhiteSpace(Search) ? null : Search.Trim();
}
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);

// Flat list rows for the individual Groups / Sectors / Teams pages.
public sealed record GroupListDto(int Id, string NameAr, string NameEn, string? Address, string? Phone, int SectorCount);
public sealed record SectorListDto(int Id, int GroupId, string GroupNameAr, string GroupNameEn, string NameAr, string NameEn, string Color, int TeamCount);
public sealed record TeamListDto(int Id, int SectorId, string SectorNameAr, string SectorNameEn, string NameAr, string NameEn, string Color, int? DefaultGenderId, IReadOnlyList<int> GradeIds, int MemberCount);

// What the signed-in user may do (GET api/auth/permissions). The client only uses it to hide buttons;
// the API always re-checks with ScopeAccessService.
//  HasFullAccess  = SuperAdmin or Admin role: every group/sector/team and everything in them.
//  CanManageUsers = SuperAdmin only: the Users & Roles page (api/users).
//  *Ids      = every id the user can manage (assignment scope expanded downwards: group -> its sectors -> their teams).
//  Lead*Ids  = same, but only from "Leader" positions (not assistants). Needed to assign other leaders.
public sealed record PermissionsDto(bool HasFullAccess, IReadOnlyList<int> GroupIds, IReadOnlyList<int> SectorIds, IReadOnlyList<int> TeamIds, IReadOnlyList<int> LeadGroupIds, IReadOnlyList<int> LeadSectorIds, IReadOnlyList<int> LeadTeamIds, bool CanManageUsers = false)
{
    public static readonly PermissionsDto None = new(false, [], [], [], [], [], []);
    public bool CanManageGroup(int id) => HasFullAccess || GroupIds.Contains(id);
    public bool CanManageSector(int id) => HasFullAccess || SectorIds.Contains(id);
    public bool CanManageTeam(int id) => HasFullAccess || TeamIds.Contains(id);
    public bool CanCreateSectors => HasFullAccess || GroupIds.Count > 0;
    public bool CanCreateTeams => HasFullAccess || SectorIds.Count > 0;
    public bool CanWorkWithMembers => HasFullAccess || TeamIds.Count > 0;
    public bool CanAssignLeaders => HasFullAccess || LeadGroupIds.Count > 0 || LeadSectorIds.Count > 0 || LeadTeamIds.Count > 0;
}

// ---- Users & Roles page (SuperAdmin only, api/users) ----------------------------------------------------------
/// <summary>Kind = "Leader" | "Member" | "Account" (sign-in only, e.g. an Admin). LockedUntil null = can sign in.</summary>
public sealed record UserDto(string Id, string Email, string NameAr, string NameEn, string Kind, IReadOnlyList<string> Roles,
    bool IsProtected, bool IsSelf, DateTimeOffset? LockedUntil, DateTime CreatedAtUtc);
public sealed record RoleDto(string Name, int UserCount, bool IsManual);

/// <summary>A sign-in account not linked to a leader or member (e.g. an Admin).</summary>
public sealed class CreateUserRequest
{
    [Required, EmailAddress, MaxLength(200)] public string Email { get; set; } = string.Empty;
    [Required, MaxLength(200)] public string DisplayName { get; set; } = string.Empty;
    [Required, MinLength(12)] public string TemporaryPassword { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
}
/// <summary>The complete set of MANUAL roles (AppRoles.Manual) the user should have; leader roles are left alone.</summary>
public sealed class UserRolesRequest { public List<string> Roles { get; set; } = []; }
public sealed class ResetPasswordRequest { [Required, MinLength(12)] public string NewPassword { get; set; } = string.Empty; }

// ---- System activity (SuperAdmin only): audit trail (api/audit) + action log (api/activity) -------------------
// Times are UTC (the client shows local time). TraceId links an action (request) to the data changes it made.
public sealed record AuditChangeDto(string Field, string? Old, string? New);
public sealed record AuditEntryDto(long Id, DateTime UtcTime, string? UserEmail, string Action, string EntityType, string EntityId,
    string? LabelAr, string? LabelEn, IReadOnlyList<AuditChangeDto> Changes, string? TraceId);
public sealed record ActionLogDto(long Id, DateTime UtcTime, string? UserEmail, bool SignedIn, string Method, string Path, string? Query,
    string? Area, string? Operation, int StatusCode, int DurationMs, string? Ip, string? UserAgent, string? TraceId, int ChangeCount);
/// <summary>Last 24 hours, for the tiles on the Action log page.</summary>
public sealed record ActivitySummaryDto(int Requests, int Failed, int FailedSignIns, int DataChanges);
