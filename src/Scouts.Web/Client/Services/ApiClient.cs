using System.Net.Http.Json;
using Microsoft.AspNetCore.Components.Forms;
using Scouts.Shared;

namespace Scouts.Web.Client.Services;

/// <summary>
/// Thin typed wrapper over HttpClient (bearer token added by ApiHttpHandler). Runs on the server, calls this app's own /api.
/// Generic helpers cover CRUD for every entity:
///   PagedAsync&lt;T&gt;("api/members", query, ("teamId", 5))   GET list (page/search + extra filters)
///   GetAsync&lt;T&gt;("api/members/5")                          GET one
///   PostAsync / PutAsync / DeleteAsync                      return HttpResponseMessage (check with AppComponentBase.SendAsync)
/// </summary>
public sealed class ApiClient(HttpClient http)
{
    /// <summary>Link for an uploaded file ("/uploads/x.jpg"). Relative to &lt;base href&gt; on purpose: same site as the page, and
    /// never the server-internal API address (Api:InternalBaseUrl), which the browser may not be able to reach.</summary>
    public string? FileUrl(string? path) => string.IsNullOrWhiteSpace(path) ? null : path.TrimStart('/');

    // ---- generic CRUD -------------------------------------------------------------------------
    public Task<PagedResult<T>?> PagedAsync<T>(string url, PagedQuery q, params (string Name, object? Value)[] filters)
    {
        var parts = new List<string> { $"page={q.Page}", $"pageSize={q.PageSize}" };
        if (!string.IsNullOrWhiteSpace(q.Search)) parts.Add($"search={Uri.EscapeDataString(q.Search.Trim())}");
        parts.AddRange(filters.Where(f => f.Value is not null).Select(f => $"{f.Name}={Uri.EscapeDataString(Convert.ToString(f.Value, System.Globalization.CultureInfo.InvariantCulture)!)}"));
        return http.GetFromJsonAsync<PagedResult<T>>($"{url}?{string.Join('&', parts)}");
    }
    public Task<T?> GetAsync<T>(string url) => http.GetFromJsonAsync<T>(url);
    public Task<HttpResponseMessage> PostAsync<T>(string url, T body) => http.PostAsJsonAsync(url, body);
    public Task<HttpResponseMessage> PutAsync<T>(string url, T body) => http.PutAsJsonAsync(url, body);
    public Task<HttpResponseMessage> DeleteAsync(string url) => http.DeleteAsync(url);

    // ---- cached lookups (rarely change) ---------------------------------------------------------
    private LookupsDto? _lookups;
    public async Task<LookupsDto> GetLookupsAsync() => _lookups ??= await http.GetFromJsonAsync<LookupsDto>("api/lookups") ?? new LookupsDto([], [], []);
    /// <summary>Scoped tree for team/sector dropdowns. Not cached: changes when structure is edited.</summary>
    public async Task<StructureDto> GetStructureAsync() => await http.GetFromJsonAsync<StructureDto>("api/structure") ?? new StructureDto([]);

    // ---- specific endpoints -----------------------------------------------------------------------
    public Task<CurrentProfileDto?> GetProfileAsync() => http.GetFromJsonAsync<CurrentProfileDto>("api/auth/profile");
    public Task<DashboardDto?> GetDashboardAsync() => http.GetFromJsonAsync<DashboardDto>("api/dashboard");
    public Task<List<PromotionPreviewDto>?> GetPromotionPreviewAsync(int? teamId = null) => http.GetFromJsonAsync<List<PromotionPreviewDto>>(teamId.HasValue ? $"api/promotions/preview?teamId={teamId}" : "api/promotions/preview");
    public Task<HttpResponseMessage> ExecutePromotionAsync(PromotionRunRequest request) => http.PostAsJsonAsync("api/promotions/execute", request);
    public Task<List<AttendanceDto>?> GetAttendanceAsync(int meetingId) => http.GetFromJsonAsync<List<AttendanceDto>>($"api/meetings/{meetingId}/attendance");
    public Task<HttpResponseMessage> SaveAttendanceAsync(int meetingId, IEnumerable<AttendanceRequest> rows) => http.PutAsJsonAsync($"api/meetings/{meetingId}/attendance", rows);

    /// <summary>Uploads one file as multipart "file". Max 5 MB (API limit too).</summary>
    public async Task<HttpResponseMessage> UploadAsync(string url, IBrowserFile file)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(file.OpenReadStream(5 * 1024 * 1024)), "file", file.Name);
        return await http.PostAsync(url, content);
    }
}
