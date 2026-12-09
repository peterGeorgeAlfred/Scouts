using System.Net;
using System.Text.Json;

namespace Scouts.Client.Services;

/// <summary>Turns an API error response into a short, readable message.</summary>
public static class ApiErrors
{
    /// <summary>Loads data for a page, returning null instead of throwing so the page can show an error state.</summary>
    public static async Task<T?> TryLoadAsync<T>(Func<Task<T?>> load) where T : class
    {
        try { return await load(); }
        catch (Exception) { return null; }
    }

    public static async Task<string> ReadAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            switch (root.ValueKind)
            {
                case JsonValueKind.String:
                    return root.GetString() ?? body;
                case JsonValueKind.Array:
                    return string.Join(" ", root.EnumerateArray().Select(x => x.ToString()));
                case JsonValueKind.Object when root.TryGetProperty("errors", out var errors):
                    return string.Join(" ", errors.EnumerateObject().SelectMany(p => p.Value.EnumerateArray().Select(m => m.GetString())));
                case JsonValueKind.Object when root.TryGetProperty("title", out var title):
                    return title.GetString() ?? body;
            }
        }
        catch (JsonException) { }

        if (!string.IsNullOrWhiteSpace(body) && body.Length < 300 && !body.TrimStart().StartsWith('<')) return body;
        return response.StatusCode switch
        {
            HttpStatusCode.Forbidden => "You do not have permission to do this.",
            HttpStatusCode.Unauthorized => "Your session has expired. Please sign in again.",
            HttpStatusCode.NotFound => "The item was not found.",
            _ => "Something went wrong. Please try again."
        };
    }
}
