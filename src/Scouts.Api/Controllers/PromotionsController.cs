using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

// Scope-based: needs to manage at least one sector (sector/group leaders + assistants) or SuperAdmin.
[ApiController, Route("api/promotions"), Authorize]
public sealed class PromotionsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet("preview")]
    public async Task<ActionResult<IReadOnlyList<PromotionPreviewDto>>> Preview([FromQuery] int? groupId, [FromQuery] int? sectorId, [FromQuery] int? teamId, CancellationToken ct)
    {
        if (!(await access.GetAsync(ct)).CanCreateTeams) return Forbid();
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        var query = db.Members.AsNoTracking().Where(x => x.Status == MemberStatus.Active && allowed.Contains(x.TeamId));
        if (teamId.HasValue) query = query.Where(x => x.TeamId == teamId);
        if (sectorId.HasValue) query = query.Where(x => x.Team.SectorId == sectorId);
        if (groupId.HasValue) query = query.Where(x => x.Team.Sector.GroupId == groupId);
        var members = await query.Include(x => x.AcademicGrade).Include(x => x.Team).ToListAsync(ct);
        // Targets must be in scope too: a sector can hold teams the user does not manage.
        var teamGrades = await db.TeamGrades.AsNoTracking().Where(x => allowed.Contains(x.TeamId)).Select(x => new { x.TeamId, x.AcademicGradeId, x.Team.SectorId, x.Team.DefaultGenderId }).ToListAsync(ct);
        var result = new List<PromotionPreviewDto>();
        foreach (var member in members)
        {
            var next = member.AcademicGrade.NextGradeId.HasValue ? await db.AcademicGrades.AsNoTracking().SingleAsync(x => x.Id == member.AcademicGrade.NextGradeId, ct) : null;
            int? suggestedTeam = null;
            if (next is not null)
            {
                suggestedTeam = teamGrades.Where(x => x.AcademicGradeId == next.Id && x.SectorId == member.Team.SectorId && (x.DefaultGenderId == null || x.DefaultGenderId == member.GenderId)).Select(x => (int?)x.TeamId).FirstOrDefault();
                if (suggestedTeam is null && teamGrades.Any(x => x.TeamId == member.TeamId && x.AcademicGradeId == next.Id)) suggestedTeam = member.TeamId;
            }
            result.Add(new PromotionPreviewDto(member.Id, member.FullNameAr, member.FullNameEn, member.AcademicGradeId, member.AcademicGrade.NameAr, member.AcademicGrade.NameEn, next?.Id, next?.NameAr, next?.NameEn, member.TeamId, suggestedTeam, next is not null && suggestedTeam.HasValue));
        }
        return result;
    }

    [HttpPost("execute")]
    public async Task<ActionResult<PromotionResultDto>> Execute(PromotionRunRequest request, CancellationToken ct)
    {
        if (request.MemberIds.Count == 0) return BadRequest("Select at least one member from the preview.");
        if (!(await access.GetAsync(ct)).CanCreateTeams) return Forbid();
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        var members = await db.Members.Include(x => x.AcademicGrade).Include(x => x.Team).Where(x => request.MemberIds.Contains(x.Id) && x.Status == MemberStatus.Active).ToListAsync(ct);
        if (members.Any(x => !allowed.Contains(x.TeamId))) return Forbid();
        var run = new PromotionRun { AcademicYear = request.AcademicYear, ExecutedByUserId = access.UserId! };
        db.PromotionRuns.Add(run);
        var skipped = 0;
        foreach (var member in members)
        {
            if (!member.AcademicGrade.NextGradeId.HasValue) { skipped++; continue; }
            var nextGradeId = member.AcademicGrade.NextGradeId.Value;
            var targetTeamId = await db.TeamGrades.Where(x => allowed.Contains(x.TeamId) && x.AcademicGradeId == nextGradeId && x.Team.SectorId == member.Team.SectorId && (x.Team.DefaultGenderId == null || x.Team.DefaultGenderId == member.GenderId)).Select(x => (int?)x.TeamId).FirstOrDefaultAsync(ct);
            if (targetTeamId is null && await db.TeamGrades.AnyAsync(x => x.TeamId == member.TeamId && x.AcademicGradeId == nextGradeId, ct)) targetTeamId = member.TeamId;
            if (targetTeamId is null) { skipped++; continue; }
            db.MemberGradeHistories.Add(new MemberGradeHistory { MemberId = member.Id, FromGradeId = member.AcademicGradeId, ToGradeId = nextGradeId, FromTeamId = member.TeamId, ToTeamId = targetTeamId.Value, PromotionRunId = run.Id });
            member.AcademicGradeId = nextGradeId; member.TeamId = targetTeamId.Value; run.PromotedCount++;
        }
        skipped += request.MemberIds.Distinct().Count() - members.Count;
        await db.SaveChangesAsync(ct);
        return new PromotionResultDto(run.Id, run.PromotedCount, skipped);
    }
}
