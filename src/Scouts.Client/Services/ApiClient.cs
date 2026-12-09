using Microsoft.AspNetCore.Components.Forms;
using System.Net.Http.Json;
using Scouts.Shared;

namespace Scouts.Client.Services;

public sealed class ApiClient(HttpClient http)
{
    public string? FileUrl(string? path) => string.IsNullOrWhiteSpace(path) ? null : new Uri(http.BaseAddress!, path.TrimStart('/')).ToString();
    public Task<CurrentProfileDto?> GetProfileAsync() => http.GetFromJsonAsync<CurrentProfileDto>("api/auth/profile");
    public async Task<HttpResponseMessage> UploadOwnFileAsync(IBrowserFile file, bool certificate)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(file.OpenReadStream(5 * 1024 * 1024)), "file", file.Name);
        return await http.PostAsync($"api/auth/profile/{(certificate ? "birth-certificate" : "image")}", content);
    }
    public Task<DashboardDto?> GetDashboardAsync() => http.GetFromJsonAsync<DashboardDto>("api/dashboard");
    public Task<StructureDto?> GetStructureAsync() => http.GetFromJsonAsync<StructureDto>("api/structure");
    public Task<LookupsDto?> GetLookupsAsync() => http.GetFromJsonAsync<LookupsDto>("api/lookups");
    public Task<List<MemberDto>?> GetMembersAsync(int? teamId = null) => http.GetFromJsonAsync<List<MemberDto>>(teamId.HasValue ? $"api/members?teamId={teamId}" : "api/members");
    public Task<List<LeaderDto>?> GetLeadersAsync() => http.GetFromJsonAsync<List<LeaderDto>>("api/leaders");
    public async Task<HttpResponseMessage> CreateLeaderAsync(LeaderRequest request) => await http.PostAsJsonAsync("api/leaders", request);
    public async Task<HttpResponseMessage> AssignLeaderAsync(LeaderAssignmentRequest request) => await http.PostAsJsonAsync("api/leaders/assignments", request);
    public Task<List<MeetingDto>?> GetMeetingsAsync(int? teamId = null) => http.GetFromJsonAsync<List<MeetingDto>>(teamId.HasValue ? $"api/meetings?teamId={teamId}" : "api/meetings");
    public Task<List<AttendanceDto>?> GetAttendanceAsync(int meetingId) => http.GetFromJsonAsync<List<AttendanceDto>>($"api/meetings/{meetingId}/attendance");
    public Task<List<PromotionPreviewDto>?> GetPromotionPreviewAsync(int? teamId = null) => http.GetFromJsonAsync<List<PromotionPreviewDto>>(teamId.HasValue ? $"api/promotions/preview?teamId={teamId}" : "api/promotions/preview");
    public async Task<HttpResponseMessage> CreateMemberAsync(MemberRequest request) => await http.PostAsJsonAsync("api/members", request);
    public async Task<HttpResponseMessage> UploadMemberImageAsync(int memberId, IBrowserFile file)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(file.OpenReadStream(5 * 1024 * 1024)), "file", file.Name);
        return await http.PostAsync($"api/members/{memberId}/profile-image", content);
    }
    public async Task<HttpResponseMessage> UploadLeaderFileAsync(int leaderId, IBrowserFile file, bool certificate)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StreamContent(file.OpenReadStream(5 * 1024 * 1024)), "file", file.Name);
        return await http.PostAsync($"api/leaders/{leaderId}/{(certificate ? "birth-certificate" : "profile-image")}", content);
    }
    public async Task<HttpResponseMessage> CreateMeetingAsync(MeetingRequest request) => await http.PostAsJsonAsync("api/meetings", request);
    public async Task<HttpResponseMessage> SaveAttendanceAsync(int meetingId, IEnumerable<AttendanceRequest> rows) => await http.PutAsJsonAsync($"api/meetings/{meetingId}/attendance", rows);
    public async Task<HttpResponseMessage> ExecutePromotionAsync(PromotionRunRequest request) => await http.PostAsJsonAsync("api/promotions/execute", request);
    public async Task<HttpResponseMessage> CreateGroupAsync(GroupRequest request) => await http.PostAsJsonAsync("api/structure/groups", request);
    public async Task<HttpResponseMessage> CreateSectorAsync(SectorRequest request) => await http.PostAsJsonAsync("api/structure/sectors", request);
    public async Task<HttpResponseMessage> CreateTeamAsync(TeamRequest request) => await http.PostAsJsonAsync("api/structure/teams", request);
}
