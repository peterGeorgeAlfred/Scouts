using Microsoft.Extensions.Localization;

namespace Scouts.Web.Client.Services;

/// <summary>
/// Standard .NET IStringLocalizer on top of UiStateService, so any component can use the official API:
///   @inject IStringLocalizer L   ...   @L["Save"]
/// Prefer T("Key") inside pages (AppComponentBase) – it also re-renders on language change.
/// </summary>
public sealed class JsonStringLocalizer(UiStateService ui) : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, ui.T(name), ui.T(name) == name);
    public LocalizedString this[string name, params object[] arguments] => new(name, string.Format(ui.T(name), arguments), ui.T(name) == name);
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}
