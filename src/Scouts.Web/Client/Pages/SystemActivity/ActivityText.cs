using MudBlazor;
using Scouts.Shared;

namespace Scouts.Web.Client.Pages.SystemActivity;

/// <summary>
/// Readable, translated texts for the Super admin "system activity" pages (AuditTrail, ActionLog and their dialogs).
/// The API stores technical values (area "members", method "PUT", entity "Member", UTC times); this turns them into
/// words in the current language. Unknown values fall back to the raw value, so nothing ever shows a missing key.
/// </summary>
public static class ActivityText
{
    // API area (first path segment) -> existing translation key.
    private static readonly Dictionary<string, string> AreaKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["groups"] = "Groups", ["sectors"] = "Sectors", ["teams"] = "Teams", ["members"] = "Members", ["leaders"] = "Leaders",
        ["meetings"] = "Meetings", ["promotions"] = "Promotions", ["users"] = "Users", ["dashboard"] = "Dashboard",
        ["structure"] = "Structure", ["audit"] = "AuditTrail", ["activity"] = "ActionLog",
        ["auth"] = "Area_auth", ["lookups"] = "Area_lookups", ["identity"] = "Area_identity"
    };

    public static string Area(Func<string, string> t, string? area) =>
        area is not null && AreaKeys.TryGetValue(area, out var key) ? t(key) : area ?? "—";

    /// <summary>"Members · Edit", or "Sign in" / "Session renewed" for the identity endpoints.</summary>
    public static string Action(Func<string, string> t, ActionLogDto x) => (x.Area, x.Operation) switch
    {
        ("identity", "login") => t("Action_SignIn"),
        ("identity", "refresh") => t("Action_Refresh"),
        _ => $"{Area(t, x.Area)} · {Known(t, $"Method_{x.Method}", x.Method)}"
    };

    public static string Entity(Func<string, string> t, string type) => Known(t, $"Entity_{type}", type);

    public static Color StatusColor(int status) => status switch { < 300 => Color.Success, < 400 => Color.Info, < 500 => Color.Warning, _ => Color.Error };

    public static Color AuditColor(string action) => action switch { "Created" => Color.Success, "Deleted" => Color.Error, _ => Color.Info };

    /// <summary>UTC from the API -> the viewer's local time, formatted for the current culture.</summary>
    public static string Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime().ToString("g");

    /// <summary>Local date filter -> UTC instant for the API (from = start of day, to = start of the next day).</summary>
    public static string? UtcStart(DateTime? localDate, bool endOfDay = false) =>
        localDate is null ? null : DateTime.SpecifyKind(localDate.Value.Date.AddDays(endOfDay ? 1 : 0), DateTimeKind.Local).ToUniversalTime().ToString("o");

    // T() returns the key itself when it is missing: use the raw value instead in that case.
    private static string Known(Func<string, string> t, string key, string fallback)
    {
        var text = t(key);
        return text == key ? fallback : text;
    }
}
