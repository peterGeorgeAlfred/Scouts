using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

[ApiController, Route("api/meetings"), Authorize(Roles = AppRoles.LeadershipRoles)]
public sealed class MeetingsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MeetingDto>>> Get([FromQuery] int? teamId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        if (teamId.HasValue && !allowed.Contains(teamId.Value)) return Forbid();
        var query = db.Meetings.AsNoTracking().Where(x => allowed.Contains(x.TeamId));
        if (teamId.HasValue) query = query.Where(x => x.TeamId == teamId);
        if (from.HasValue) query = query.Where(x => x.Date >= from);
        if (to.HasValue) query = query.Where(x => x.Date <= to);
        return await query.OrderByDescending(x => x.Date).ThenByDescending(x => x.StartTime).Select(x => new MeetingDto(x.Id, x.TeamId, x.Team.NameAr, x.Team.NameEn, x.Date, x.StartTime, x.ScoutLesson, x.ReligiousLesson, x.CulturalLesson, x.AmountCollected, x.CollectedByLeaderId, x.Notes,
            x.Attendance.Count(a => a.Status == AttendanceStatus.Present), x.Attendance.Count(a => a.Status == AttendanceStatus.Absent), x.Attendance.Count(a => a.Status == AttendanceStatus.Excused), x.Attendance.Count(a => a.Status == AttendanceStatus.Late))).ToListAsync(ct);
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(MeetingRequest request, CancellationToken ct)
    {
        if (!await access.CanAccessTeamAsync(request.TeamId, ct)) return Forbid();
        if (request.AmountCollected > 0 && request.CollectedByLeaderId is null) return BadRequest("Select the leader who holds the collected amount.");
        if (request.CollectedByLeaderId.HasValue && !await db.Leaders.AnyAsync(x => x.Id == request.CollectedByLeaderId && x.IsActive, ct)) return BadRequest("Leader not found.");
        var meeting = new Meeting { TeamId = request.TeamId, Date = request.Date, StartTime = request.StartTime, ScoutLesson = request.ScoutLesson.Trim(), ReligiousLesson = request.ReligiousLesson.Trim(), CulturalLesson = request.CulturalLesson.Trim(), AmountCollected = request.AmountCollected, CollectedByLeaderId = request.CollectedByLeaderId, Notes = request.Notes?.Trim() };
        db.Meetings.Add(meeting); await db.SaveChangesAsync(ct);
        var memberIds = await db.Members.Where(x => x.TeamId == request.TeamId && x.Status == MemberStatus.Active).Select(x => x.Id).ToListAsync(ct);
        db.AttendanceRecords.AddRange(memberIds.Select(id => new AttendanceRecord { MeetingId = meeting.Id, MemberId = id, Status = AttendanceStatus.Absent, RecordedByUserId = access.UserId! }));
        if (request.AmountCollected > 0)
            db.BudgetTransactions.Add(new BudgetTransaction { TeamId = request.TeamId, LeaderId = request.CollectedByLeaderId!.Value, MeetingId = meeting.Id, Type = BudgetTransactionType.Income, Amount = request.AmountCollected, Date = request.Date, Notes = $"Meeting collection: {request.Date:yyyy-MM-dd}" });
        await db.SaveChangesAsync(ct);
        return Created($"api/meetings/{meeting.Id}", meeting.Id);
    }

    [HttpGet("{meetingId:int}/attendance")]
    public async Task<ActionResult<IReadOnlyList<AttendanceDto>>> GetAttendance(int meetingId, CancellationToken ct)
    {
        var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, ct);
        if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        return await db.AttendanceRecords.AsNoTracking().Where(x => x.MeetingId == meetingId).OrderBy(x => x.Member.FullNameEn)
            .Select(x => new AttendanceDto(x.MemberId, x.Member.FullNameAr, x.Member.FullNameEn, x.Status, x.Notes)).ToListAsync(ct);
    }

    [HttpPut("{meetingId:int}/attendance")]
    public async Task<IActionResult> SaveAttendance(int meetingId, List<AttendanceRequest> requests, CancellationToken ct)
    {
        var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, ct); if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        if (requests.Select(x => x.MemberId).Distinct().Count() != requests.Count) return BadRequest("Duplicate member rows are not allowed.");
        var validIds = await db.Members.Where(x => x.TeamId == meeting.TeamId && requests.Select(r => r.MemberId).Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        if (validIds.Count != requests.Count) return BadRequest("One or more members do not belong to this meeting's team.");
        var records = await db.AttendanceRecords.Where(x => x.MeetingId == meetingId).ToDictionaryAsync(x => x.MemberId, ct);
        foreach (var item in requests)
        {
            if (records.TryGetValue(item.MemberId, out var record)) { record.Status = item.Status; record.Notes = item.Notes?.Trim(); record.RecordedByUserId = access.UserId!; }
            else db.AttendanceRecords.Add(new AttendanceRecord { MeetingId = meetingId, MemberId = item.MemberId, Status = item.Status, Notes = item.Notes?.Trim(), RecordedByUserId = access.UserId! });
        }
        await db.SaveChangesAsync(ct); return NoContent();
    }
}
