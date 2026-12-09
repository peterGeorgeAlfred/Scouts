using Microsoft.AspNetCore.Components;
using System.Net.Http.Json;

namespace Scouts.Client.Services;

public sealed class UiStateService(BrowserStorage storage, NavigationManager navigation)
{
    private Dictionary<string, string> _strings = new(StringComparer.OrdinalIgnoreCase);
    public string Language { get; private set; } = "en";
    public bool IsDark { get; set; }
    public bool IsRtl => Language == "ar";
    public bool IsInitialized { get; private set; }
    public event Action? Changed;

    public async Task InitializeAsync()
    {
        if (IsInitialized) return;
        IsInitialized = true;
        Language = await storage.GetAsync("language") is "ar" ? "ar" : "en";
        IsDark = string.Equals(await storage.GetAsync("theme"), "dark", StringComparison.Ordinal);
        await LoadStringsAsync();
        await storage.ApplyDocumentAsync(Language, IsDark);
        Changed?.Invoke();
    }
    public string T(string key) => _strings.TryGetValue(key, out var value) ? value : key;
    public async Task ToggleThemeAsync()
    {
        IsDark = !IsDark; await storage.SetAsync("theme", IsDark ? "dark" : "light"); await storage.ApplyDocumentAsync(Language, IsDark); Changed?.Invoke();
    }
    public async Task SetLanguageAsync(string language)
    {
        Language = language == "ar" ? "ar" : "en"; await storage.SetAsync("language", Language); await LoadStringsAsync(); await storage.ApplyDocumentAsync(Language, IsDark); Changed?.Invoke();
    }
    private async Task LoadStringsAsync()
    {
        using var client = new HttpClient { BaseAddress = new Uri(navigation.BaseUri) };
        _strings = await client.GetFromJsonAsync<Dictionary<string, string>>($"i18n/{Language}.json") ?? [];
    }
}
