using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Scouts.Client.Services;

/// <summary>
/// Language + theme state for the whole app (one instance, registered as Singleton-like Scoped in WASM).
///
/// HOW TRANSLATION WORKS (see docs/LOCALIZATION.md):
///  - Texts live in Resources/en.json and Resources/ar.json, compiled INTO the assembly as embedded resources.
///    Both are loaded once at startup -> switching language is instant, offline-safe, no HTTP call, no page reload.
///  - Components call T("Key") (from AppComponentBase) or inject IStringLocalizer (JsonStringLocalizer) and use L["Key"].
///  - SetLanguageAsync sets CultureInfo (dates, numbers, MudBlazor pickers), html lang/dir, and raises Changed.
///    AppComponentBase subscribes to Changed and re-renders every page/component automatically.
///  - Missing key => the key itself is shown, so missing translations are easy to spot.
/// </summary>
public sealed class UiStateService(BrowserStorage storage)
{
    private static readonly Dictionary<string, Dictionary<string, string>> Texts = LoadAll();
    private Dictionary<string, string> _strings = Texts["en"];

    public string Language { get; private set; } = "en";
    public bool IsDark { get; private set; }
    public bool IsRtl => Language == "ar";
    public bool IsInitialized { get; private set; }

    /// <summary>Raised after language or theme changes. Subscribers must call InvokeAsync(StateHasChanged).</summary>
    public event Action? Changed;

    /// <summary>Called once from Program.cs BEFORE the first render, so there is no English flash for Arabic users.</summary>
    public async Task InitializeAsync()
    {
        if (IsInitialized) return;
        IsInitialized = true;
        ApplyLanguage(await storage.GetAsync("language") is "ar" ? "ar" : "en");
        IsDark = string.Equals(await storage.GetAsync("theme"), "dark", StringComparison.Ordinal);
        await storage.ApplyDocumentAsync(Language, IsDark);
    }

    public string T(string key) => _strings.TryGetValue(key, out var value) ? value : Texts["en"].GetValueOrDefault(key, key);
    public string T(string key, params object[] args) => string.Format(T(key), args);

    /// <summary>Pick the Arabic or English variant of a DB value (falls back to the other if empty).</summary>
    public string N(string? ar, string? en) => IsRtl ? (string.IsNullOrWhiteSpace(ar) ? en ?? "" : ar) : (string.IsNullOrWhiteSpace(en) ? ar ?? "" : en);

    public async Task ToggleThemeAsync()
    {
        IsDark = !IsDark;
        await storage.SetAsync("theme", IsDark ? "dark" : "light");
        await storage.ApplyDocumentAsync(Language, IsDark);
        Changed?.Invoke();
    }

    public async Task SetLanguageAsync(string language)
    {
        ApplyLanguage(language == "ar" ? "ar" : "en");
        await storage.SetAsync("language", Language);
        await storage.ApplyDocumentAsync(Language, IsDark);
        Changed?.Invoke();
    }

    private void ApplyLanguage(string language)
    {
        Language = language;
        _strings = Texts[language];
        // ar-EG = Gregorian calendar (ar-SA would switch pickers to Hijri). Needs BlazorWebAssemblyLoadAllGlobalizationData=true.
        var culture = CultureInfo.GetCultureInfo(language == "ar" ? "ar-EG" : "en-US");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
    }

    private static Dictionary<string, Dictionary<string, string>> LoadAll()
    {
        var asm = Assembly.GetExecutingAssembly();
        Dictionary<string, string> Read(string lang)
        {
            // Embedded resource name = <RootNamespace>.Resources.<file>
            using var stream = asm.GetManifestResourceStream($"Scouts.Client.Resources.{lang}.json")
                ?? throw new InvalidOperationException($"Missing embedded translation file Resources/{lang}.json");
            return new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [], StringComparer.OrdinalIgnoreCase);
        }
        return new() { ["en"] = Read("en"), ["ar"] = Read("ar") };
    }
}
