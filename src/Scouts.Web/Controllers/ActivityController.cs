using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;
using Scouts.Web.Services;
using Scouts.Shared;

namespace Scouts.Web.Controllers;

/// <summary>
/// ACTION LOG (read-only) - SuperAdmin only. One row per API request, written by ActionLogMiddleware
/// (Services/Audit/ActionLogging.cs). ChangeCount = audit rows made by that request (same TraceId).
/// </summary>
[ApiController, Route("api/activity"), Authorize(Policy = AppPolicies.SuperAdminOnly)]
public sealed class ActivityController(AppDbContext db) : ControllerBase
{
    /// <param name="method">GET | POST | PUT | DELETE.</param>
    /// <param name="outcome">success (status &lt; 400) | failed (&gt;= 400) | signins (all sign-in attempts) | failedsignins.</param>
    /// <param name="from">UTC instant, inclusive.</param>  <param name="to">UTC instant, exclusive.</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ActionLogDto>>> Get([FromQuery] PagedQuery q, [FromQuery] string? method, [FromQuery] string? outcome,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? traceId, CancellationToken ct)
    {
        var query = db.ActionLogs.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(method)) query = query.Where(x => x.Method == method.ToUpperInvariant());
        query = outcome?.ToLowerInvariant() switch
        {
            "success" => query.Where(x => x.StatusCode < 400),
            "failed" => query.Where(x => x.StatusCode >= 400),
            "signins" => query.Where(x => x.Area == "identity" && x.Operation == "login"),
            "failedsignins" => query.Where(x => x.Area == "identity" && x.Operation == "login" && x.StatusCode >= 400),
            _ => query
        };
        if (from.HasValue) query = query.Where(x => x.UtcTime >= from.Value.ToUniversalTime());
        if (to.HasValue) query = query.Where(x => x.UtcTime < to.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(traceId)) query = query.Where(x => x.TraceId == traceId);
        if (q.Term is { } t) query = query.Where(x => (x.UserEmail != null && x.UserEmail.Contains(t)) || x.Path.Contains(t) || (x.Ip != null && x.Ip.Contains(t)));

        return await query.OrderByDescending(x => x.Id)
            .Select(x => new ActionLogDto(x.Id, x.UtcTime, x.UserEmail, x.UserId != null, x.Method, x.Path, x.Query, x.Area, x.Operation, x.StatusCode,
                x.DurationMs, x.Ip, x.UserAgent, x.TraceId, db.AuditEntries.Count(a => a.TraceId == x.TraceId)))
            .ToPagedAsync(q, ct);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ActivitySummaryDto>> Summary(CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddHours(-24);
        var logs = db.ActionLogs.AsNoTracking().Where(x => x.UtcTime >= since);
        return new ActivitySummaryDto(
            await logs.CountAsync(ct),
            await logs.CountAsync(x => x.StatusCode >= 400, ct),
            await logs.CountAsync(x => x.Area == "identity" && x.Operation == "login" && x.StatusCode >= 400, ct),
            await db.AuditEntries.AsNoTracking().CountAsync(x => x.UtcTime >= since, ct));
    }
}
