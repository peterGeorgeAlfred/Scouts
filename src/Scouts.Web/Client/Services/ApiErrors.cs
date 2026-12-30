using System.Net;
using System.Text.Json;

namespace Scouts.Web.Client.Services;

/// <summary>
/// Turns any API failure into a short, TRANSLATED, user-friendly message (English / Arabic). Never shows raw exceptions,
/// stack traces, HTML error pages or server internals.
///  - ReadAsync(response): for a non-success response. 4xx: the API's own message when it sent one (validation text,
///    "Team not found."...), otherwise a translated text per status. 5xx: always a translated text.
///  - Describe(exception): for a thrown exception (server unreachable, timeout, HttpRequestException with status, bad JSON...).
/// Static so pages keep calling ApiErrors.ReadAsync(...) / ApiErrors.Describe(ex) without injecting anything.
/// Translate defaults to UiStateService.TextForCurrentCulture: the language of the user whose circuit is running. (Blazor
/// Server shares this static between ALL users, so never set it to one user's UiStateService.T.)
/// </summary>
public static class ApiErrors
{
    /// <summary>Translation function (key -> text) in the current user's language.</summary>
    public static Func<string, string> Translate { get; set; } = UiStateService.TextForCurrentCulture;

    public static string Text(string key) => Translate(key);

    /// <summary>Loads data for a page, returning null instead of throwing so the page can show an error state.</summary>
    public static async Task<T?> TryLoadAsync<T>(Func<Task<T?>> load) where T : class
    {
        try { return await load(); }
        catch (Exception) { return null; }
    }

    /// <summary>Friendly message for an exception thrown while calling the API (or anything else).</summary>
    public static string Describe(Exception exception) => exception switch
    {
        ServerUnavailableException { TimedOut: true } => Text("Error_Timeout"),
        ServerUnavailableException => Text("Error_ServerDown"),
        HttpRequestException { StatusCode: { } code } => FromStatus(code),
        TaskCanceledException => Text("Error_Timeout"),
        _ => Text("Error_Unknown")
    };

    /// <summary>Friendly message for a non-success API response.</summary>
    public static async Task<string> ReadAsync(HttpResponseMessage response)
    {
        var code = (int)response.StatusCode;
        // Status codes whose body is never useful to show.
        if (code is 401 or 403 or 429 || code >= 500) return FromStatus(response.StatusCode);

        string body;
        try { body = await response.Content.ReadAsStringAsync(); }
        catch (Exception) { return FromStatus(response.StatusCode); }

        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            switch (root.ValueKind)
            {
                case JsonValueKind.String when !string.IsNullOrWhiteSpace(root.GetString()):
                    return root.GetString()!;                                    // BadRequest("Team not found.")
                case JsonValueKind.Array:
                    return string.Join(" ", root.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Object && x.TryGetProperty("description", out var d) ? d.GetString() : x.ToString()));
                case JsonValueKind.Object when root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object:
                    return string.Join(" ", errors.EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Select(m => m.GetString())));
                case JsonValueKind.Object when root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String:
                    return detail.GetString()!;
                // ProblemDetails "title" is a generic English phrase ("Not Found") -> use the translated text instead.
            }
        }
        catch (JsonException)
        {
            if (!string.IsNullOrWhiteSpace(body) && body.Length < 300 && !body.TrimStart().StartsWith('<')) return body;
        }
        return FromStatus(response.StatusCode);
    }

    private static string FromStatus(HttpStatusCode status) => (int)status switch
    {
        400 or 422 => Text("Error_BadRequest"),
        401 => Text("SessionExpired"),
        403 => Text("Forbidden"),
        404 => Text("Error_NotFound"),
        409 => Text("Error_Conflict"),
        429 => Text("Error_TooMany"),
        502 or 503 or 504 => Text("Error_Unavailable"),
        >= 500 => Text("Error_Server"),
        _ => Text("Error_Unknown")
    };
}
