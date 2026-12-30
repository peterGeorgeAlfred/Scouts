using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Scouts.Web.Data;
using Scouts.Web.Services;
using Scouts.Shared;

namespace Scouts.Web.Controllers;

/// <summary>
/// AUDIT TRAIL (read-only) - SuperAdmin only. Rows are written by AppDbContext.SaveChangesAsync for every data change
/// (see Services/Audit/AuditCollector.cs). Nobody can edit or delete them through the API.
/// </summary>
[ApiController, Route("api/audit"), Authorize(Policy = AppPolicies.SuperAdminOnly)]
public sealed class AuditController(AppDbContext db) : ControllerBase
{
    /// <param name="entityType">e.g. Member, Leader, User, UserRole (GET api/audit/entity-types).</param>
    /// <param name="action">Created | Updated | Deleted.</param>
    /// <param name="from">UTC instant, inclusive.</param>  <param name="to">UTC instant, exclusive.</param>
    /// <param name="traceId">Only the changes made by one request (link from the action log).</param>
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditEntryDto>>> Get([FromQuery] PagedQuery q, [FromQuery] string? entityType, [FromQuery] string? action,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? traceId, CancellationToken ct)
    {
        var query = db.AuditEntries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(x => x.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Action == action);
        if (from.HasValue) query = query.Where(x => x.UtcTime >= from.Value.ToUniversalTime());
        if (to.HasValue) query = query.Where(x => x.UtcTime < to.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(traceId)) query = query.Where(x => x.TraceId == traceId);
        if (q.Term is { } t) query = query.Where(x => (x.UserEmail != null && x.UserEmail.Contains(t)) || x.EntityId == t
            || (x.LabelEn != null && x.LabelEn.Contains(t)) || (x.LabelAr != null && x.LabelAr.Contains(t)));

        var page = await query.OrderByDescending(x => x.Id).ToPagedAsync(q, ct);
        return new PagedResult<AuditEntryDto>(page.Items.Select(Map).ToList(), page.TotalCount);
    }

    /// <summary>Entity types that have audit rows (filter dropdown). Small list: not paged.</summary>
    [HttpGet("entity-types")]
    public async Task<ActionResult<IReadOnlyList<string>>> EntityTypes(CancellationToken ct) =>
        await db.AuditEntries.AsNoTracking().Select(x => x.EntityType).Distinct().OrderBy(x => x).ToListAsync(ct);

    private static AuditEntryDto Map(AuditEntry x) => new(x.Id, x.UtcTime, x.UserEmail, x.Action, x.EntityType, x.EntityId, x.LabelAr, x.LabelEn, ParseChanges(x.Changes), x.TraceId);

    private static List<AuditChangeDto> ParseChanges(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.EnumerateArray().Select(c => new AuditChangeDto(
                c.GetProperty("f").GetString() ?? "",
                c.TryGetProperty("o", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : null,
                c.TryGetProperty("n", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null)).ToList();
        }
        catch (Exception) { return []; }
    }
}
