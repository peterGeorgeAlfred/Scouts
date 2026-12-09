using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Scouts.Api.Data;
using Scouts.Shared;

namespace Scouts.Api.Services;

/// <summary>Shared EF projections + paging helper. Keep projections here so every endpoint returns the same shape.</summary>
public static class Mappings
{
    public static readonly Expression<Func<Member, MemberDto>> Member = x => new MemberDto(
        x.Id, x.TeamId, x.FullNameAr, x.FullNameEn, x.Mobile, x.BirthDate, x.JoinDate,
        x.AcademicGradeId, x.AcademicGrade.NameAr, x.AcademicGrade.NameEn, x.GenderId, x.Gender.NameAr, x.Gender.NameEn,
        x.Status, x.ProfileImagePath, x.Address, x.GuardianName, x.GuardianMobile, x.Notes,
        x.Team.NameAr, x.Team.NameEn, x.Email, x.NationalId, x.EmergencyMobile, x.MedicalNotes);

    public static readonly Expression<Func<Meeting, MeetingDto>> Meeting = x => new MeetingDto(
        x.Id, x.TeamId, x.Team.NameAr, x.Team.NameEn, x.Date, x.StartTime, x.ScoutLesson, x.ReligiousLesson, x.CulturalLesson,
        x.AmountCollected, x.CollectedByLeaderId, x.Notes,
        x.Attendance.Count(a => a.Status == AttendanceStatus.Present), x.Attendance.Count(a => a.Status == AttendanceStatus.Absent),
        x.Attendance.Count(a => a.Status == AttendanceStatus.Excused), x.Attendance.Count(a => a.Status == AttendanceStatus.Late));

    /// <summary>Count + one page. Always call AFTER filtering and ordering.</summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PagedQuery q, CancellationToken ct) =>
        new(await query.Skip(q.Skip).Take(q.Take).ToListAsync(ct), await query.CountAsync(ct));
}
