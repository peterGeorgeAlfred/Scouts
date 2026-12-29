namespace Scouts.Api.Data;

/// <summary>
/// AUDIT TRAIL: one row per changed entity (Created / Updated / Deleted), written by AppDbContext.SaveChangesAsync
/// for EVERY save in the app (controllers, Identity's UserManager, the seeder). See Services/Audit/AuditCollector.cs.
/// No FK to users on purpose: history must survive when a user is deleted, so the e-mail is copied too.
/// UserId/UserEmail null = the system (startup seeding, background work).
/// TraceId = HttpContext.TraceIdentifier: links the rows to the ActionLog row of the same request.
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; set; }
    public DateTime UtcTime { get; set; }
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = string.Empty;      // Created | Updated | Deleted
    public string EntityType { get; set; } = string.Empty;  // Member, Leader, User, UserRole... (AuditCollector.TypeName)
    public string EntityId { get; set; } = string.Empty;
    public string? LabelAr { get; set; }                     // readable name at the time (member name, email...)
    public string? LabelEn { get; set; }
    public string Changes { get; set; } = "[]";              // JSON [{ "f": field, "o": old, "n": new }]; secrets never stored
    public string? TraceId { get; set; }
}

/// <summary>
/// ACTION LOG: one row per API request (who, what, when, result, how long, from where), written by
/// ActionLogMiddleware through a background queue so requests never wait for it. Sign-in attempts store the
/// e-mail that was typed (never the password). No request/response bodies are stored.
/// </summary>
public sealed class ActionLog
{
    public long Id { get; set; }
    public DateTime UtcTime { get; set; }
    public string? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string? Query { get; set; }
    public string? Area { get; set; }        // first segment after /api ("members") or "identity"
    public string? Operation { get; set; }   // controller action name, or "login" / "refresh" for identity
    public int StatusCode { get; set; }
    public int DurationMs { get; set; }
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
    public string? TraceId { get; set; }
}
