using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Api.Services;
using Scouts.Shared;

namespace Scouts.Api.Controllers;

/// <summary>Weekly meetings CRUD + attendance. Any leader/assistant whose scope contains the team can do everything.
/// The collected amount is mirrored into ONE BudgetTransaction (Income, MeetingId = meeting) that is kept in sync on update/delete.</summary>
[ApiController, Route("api/meetings"), Authorize]
public sealed class MeetingsController(AppDbContext db, ScopeAccessService access) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MeetingDto>>> Get([FromQuery] PagedQuery q, [FromQuery] int? teamId, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var allowed = await access.GetAllowedTeamIdsAsync(ct);
        if (teamId.HasValue && !allowed.Contains(teamId.Value)) return Forbid();
        var query = db.Meetings.AsNoTracking().Where(x => allowed.Contains(x.TeamId));
        if (teamId.HasValue) query = query.Where(x => x.TeamId == teamId);
        if (from.HasValue) query = query.Where(x => x.Date >= from);
        if (to.HasValue) query = query.Where(x => x.Date <= to);
        if (q.Term is { } t) query = query.Where(x => x.ScoutLesson.Contains(t) || x.ReligiousLesson.Contains(t) || x.CulturalLesson.Contains(t) || x.Team.NameAr.Contains(t) || x.Team.NameEn.Contains(t) || (x.Notes != null && x.Notes.Contains(t)));
        return await query.OrderByDescending(x => x.Date).ThenByDescending(x => x.StartTime).Select(Mappings.Meeting).ToPagedAsync(q, ct);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<MeetingDto>> GetById(int id, CancellationToken ct)
    {
        var dto = await db.Meetings.AsNoTracking().Where(x => x.Id == id).Select(Mappings.Meeting).SingleOrDefaultAsync(ct);
        if (dto is null) return NotFound();
        return await access.CanAccessTeamAsync(dto.TeamId, ct) ? dto : Forbid();
    }

    [HttpPost]
    public async Task<ActionResult<int>> Create(MeetingRequest request, CancellationToken ct)
    {
        if (!await access.CanAccessTeamAsync(request.TeamId, ct)) return Forbid();
        if (await Validate(request, ct) is { } error) return BadRequest(error);
        var meeting = new Meeting(); Apply(meeting, request);
        db.Meetings.Add(meeting); await db.SaveChangesAsync(ct);
        // Everyone starts as Absent; leaders then mark who came.
        var memberIds = await db.Members.Where(x => x.TeamId == request.TeamId && x.Status == MemberStatus.Active).Select(x => x.Id).ToListAsync(ct);
        db.AttendanceRecords.AddRange(memberIds.Select(id => new AttendanceRecord { MeetingId = meeting.Id, MemberId = id, Status = AttendanceStatus.Absent, RecordedByUserId = access.UserId! }));
        await SyncBudget(meeting, ct);
        await db.SaveChangesAsync(ct);
        return Created($"api/meetings/{meeting.Id}", meeting.Id);
    }

    /// <summary>Team cannot be changed after creation (attendance rows belong to that team).</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, MeetingRequest request, CancellationToken ct)
    {
        var meeting = await db.Meetings.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        if (request.TeamId != meeting.TeamId) return BadRequest("The team of an existing meeting cannot be changed.");
        if (await Validate(request, ct) is { } error) return BadRequest(error);
        Apply(meeting, request);
        await SyncBudget(meeting, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var meeting = await db.Meetings.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        // BudgetTransaction.MeetingId is NoAction -> remove first. Attendance cascades.
        db.BudgetTransactions.RemoveRange(await db.BudgetTransactions.Where(x => x.MeetingId == id).ToListAsync(ct));
        db.Meetings.Remove(meeting);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Returns ALL active team members: existing rows + new members (default Absent) added after the meeting was created.</summary>
    [HttpGet("{meetingId:int}/attendance")]
    public async Task<ActionResult<IReadOnlyList<AttendanceDto>>> GetAttendance(int meetingId, CancellationToken ct)
    {
        var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, ct);
        if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        var rows = await db.AttendanceRecords.AsNoTracking().Where(x => x.MeetingId == meetingId)
            .Select(x => new AttendanceDto(x.MemberId, x.Member.FullNameAr, x.Member.FullNameEn, x.Status, x.Notes)).ToListAsync(ct);
        var known = rows.Select(r => r.MemberId).ToHashSet();
        rows.AddRange(await db.Members.AsNoTracking().Where(x => x.TeamId == meeting.TeamId && x.Status == MemberStatus.Active && !known.Contains(x.Id))
            .Select(x => new AttendanceDto(x.Id, x.FullNameAr, x.FullNameEn, AttendanceStatus.Absent, null)).ToListAsync(ct));
        return rows.OrderBy(x => x.MemberNameEn).ToList();
    }

    [HttpPut("{meetingId:int}/attendance")]
    public async Task<IActionResult> SaveAttendance(int meetingId, List<AttendanceRequest> requests, CancellationToken ct)
    {
        var meeting = await db.Meetings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == meetingId, ct); if (meeting is null) return NotFound();
        if (!await access.CanAccessTeamAsync(meeting.TeamId, ct)) return Forbid();
        if (requests.Select(x => x.MemberId).Distinct().Count() != requests.Count) return BadRequest("Duplicate member rows are not allowed.");
        var ids = requests.Select(r => r.MemberId).ToList();
        var records = await db.AttendanceRecords.Where(x => x.MeetingId == meetingId).ToDictionaryAsync(x => x.MemberId, ct);
        // Valid = member is in the team now, or already has a row in this meeting (was moved/promoted later).
        var teamIds = await db.Members.Where(x => x.TeamId == meeting.TeamId && ids.Contains(x.Id)).Select(x => x.Id).ToListAsync(ct);
        if (ids.Any(id => !teamIds.Contains(id) && !records.ContainsKey(id))) return BadRequest("One or more members do not belong to this meeting's team.");
        foreach (var item in requests)
        {
            if (records.TryGetValue(item.MemberId, out var record)) { record.Status = item.Status; record.Notes = item.Notes?.Trim(); record.RecordedByUserId = access.UserId!; }
            else db.AttendanceRecords.Add(new AttendanceRecord { MeetingId = meetingId, MemberId = item.MemberId, Status = item.Status, Notes = item.Notes?.Trim(), RecordedByUserId = access.UserId! });
        }
        await db.SaveChangesAsync(ct); return NoContent();
    }

    // ---------------------------------------------------------------- helpers
    private async Task<string?> Validate(MeetingRequest r, CancellationToken ct)
    {
        if (r.AmountCollected > 0 && r.CollectedByLeaderId is null) return "Select the leader who holds the collected amount.";
        if (r.CollectedByLeaderId.HasValue && !await db.Leaders.AnyAsync(x => x.Id == r.CollectedByLeaderId && x.IsActive, ct)) return "Leader not found.";
        return null;
    }

    private static void Apply(Meeting m, MeetingRequest r)
    {
        m.TeamId = r.TeamId; m.Date = r.Date; m.StartTime = r.StartTime; m.ScoutLesson = r.ScoutLesson.Trim(); m.ReligiousLesson = r.ReligiousLesson.Trim();
        m.CulturalLesson = r.CulturalLesson.Trim(); m.AmountCollected = r.AmountCollected; m.CollectedByLeaderId = r.CollectedByLeaderId; m.Notes = r.Notes?.Trim();
    }

    /// <summary>Keeps exactly one Income transaction per meeting matching AmountCollected (none when 0). Caller saves.</summary>
    private async Task SyncBudget(Meeting m, CancellationToken ct)
    {
        var existing = m.Id == 0 ? null : await db.BudgetTransactions.SingleOrDefaultAsync(x => x.MeetingId == m.Id && x.Type == BudgetTransactionType.Income, ct);
        if (m.AmountCollected <= 0 || m.CollectedByLeaderId is null) { if (existing is not null) db.BudgetTransactions.Remove(existing); return; }
        existing ??= db.BudgetTransactions.Add(new BudgetTransaction { Meeting = m, Type = BudgetTransactionType.Income }).Entity;
        existing.TeamId = m.TeamId; existing.LeaderId = m.CollectedByLeaderId.Value; existing.Amount = m.AmountCollected; existing.Date = m.Date;
        existing.Notes = $"Meeting collection: {m.Date:yyyy-MM-dd}";
    }
}
