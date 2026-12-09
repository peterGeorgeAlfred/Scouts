using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/dashboard"), Authorize(Roles = AppRoles.LeadershipRoles)]
public sealed class DashboardController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get(CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        var teams = await db.Teams.AsNoTracking().Where(x => x.IsActive && allowed.Contains(x.Id))
            .Select(x => new { x.Id, x.NameAr, x.NameEn, x.Color, x.SectorId, GroupId = x.Sector.GroupId, MemberCount = x.Members.Count(m => m.Status == MemberStatus.Active) }).ToListAsync(ct);
        var teamIds = teams.Select(x => x.Id).ToList();
        var meetings = await db.Meetings.AsNoTracking().Where(x => teamIds.Contains(x.TeamId)).Select(x => new { x.Id, x.TeamId, x.Date }).ToListAsync(ct);
        var meetingIds = meetings.Select(x => x.Id).ToList();
        var attendance = await db.AttendanceRecords.AsNoTracking().Where(x => meetingIds.Contains(x.MeetingId)).Select(x => new { x.MeetingId, x.MemberId, x.Status }).ToListAsync(ct);
        var transactions = await db.BudgetTransactions.AsNoTracking().Where(x => teamIds.Contains(x.TeamId)).Select(x => new { x.TeamId, x.LeaderId, x.Type, x.Amount }).ToListAsync(ct);

        var teamStats = teams.Select(team =>
        {
            var ids = meetings.Where(x => x.TeamId == team.Id).Select(x => x.Id).ToHashSet();
            var rows = attendance.Where(x => ids.Contains(x.MeetingId)).ToList();
            var total = rows.Count;
            var attended = rows.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late);
            var absent = rows.Count(x => x.Status == AttendanceStatus.Absent);
            var collected = transactions.Where(x => x.TeamId == team.Id && x.Type is BudgetTransactionType.Income or BudgetTransactionType.TransferIn).Sum(x => x.Amount);
            return new TeamDashboardDto(team.Id, team.NameAr, team.NameEn, team.Color, team.MemberCount, ids.Count, Percentage(attended, total), Percentage(absent, total), collected);
        }).OrderBy(x => x.NameEn).ToList();

        var balances = transactions.GroupBy(x => x.LeaderId).Select(g => new
        {
            LeaderId = g.Key,
            Balance = g.Sum(x => x.Type is BudgetTransactionType.Income or BudgetTransactionType.TransferIn ? x.Amount : -x.Amount)
        }).Where(x => x.Balance != 0).ToList();
        var leaderIds = balances.Select(x => x.LeaderId).ToList();
        var leaders = await db.Leaders.AsNoTracking().Where(x => leaderIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var totalBudget = balances.Sum(x => x.Balance);
        var leaderBudgets = balances.Where(x => leaders.ContainsKey(x.LeaderId)).Select(x => new LeaderBudgetDto(x.LeaderId, leaders[x.LeaderId].FullNameAr, leaders[x.LeaderId].FullNameEn, x.Balance, totalBudget == 0 ? 0 : Math.Round(x.Balance / totalBudget * 100, 2))).OrderByDescending(x => x.Balance).ToList();

        var latestMeetingIds = meetings.OrderByDescending(x => x.Date).Take(8 * Math.Max(1, teams.Count)).Select(x => x.Id).ToHashSet();
        var frequentIds = attendance.Where(x => latestMeetingIds.Contains(x.MeetingId) && x.Status == AttendanceStatus.Absent).GroupBy(x => x.MemberId).OrderByDescending(x => x.Count()).Take(8).Select(x => x.Key).ToList();
        var frequent = await db.Members.AsNoTracking().Where(x => frequentIds.Contains(x.Id)).Select(x => new MemberDto(x.Id, x.TeamId, x.FullNameAr, x.FullNameEn, x.Mobile, x.BirthDate, x.JoinDate, x.AcademicGradeId, x.AcademicGrade.NameAr, x.AcademicGrade.NameEn, x.GenderId, x.Gender.NameAr, x.Gender.NameEn, x.Status, x.ProfileImagePath, x.Address, x.GuardianName, x.GuardianMobile, x.Notes)).ToListAsync(ct);
        frequent = frequent.OrderBy(x => frequentIds.IndexOf(x.Id)).ToList();

        var totalRows = attendance.Count;
        var totalAttended = attendance.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late);
        return new DashboardDto(
            teams.Select(x => x.GroupId).Distinct().Count(), teams.Select(x => x.SectorId).Distinct().Count(), teams.Count, teams.Sum(x => x.MemberCount),
            await db.LeaderAssignments.Where(x => x.IsActive && (x.ScopeType == ScopeType.Team && teamIds.Contains(x.ScopeId) || x.ScopeType == ScopeType.Sector && teams.Select(t => t.SectorId).Contains(x.ScopeId) || x.ScopeType == ScopeType.Group && teams.Select(t => t.GroupId).Contains(x.ScopeId))).Select(x => x.LeaderId).Distinct().CountAsync(ct),
            Percentage(totalAttended, totalRows), totalBudget, teamStats, leaderBudgets, frequent);
    }

    private static decimal Percentage(int value, int total) => total == 0 ? 0 : Math.Round((decimal)value / total * 100, 2);
}
