# Localization (Arabic / English) and RTL

## How it works
- Texts: `src/Scouts.Client/Resources/en.json` and `ar.json`, embedded into the DLL (`<EmbeddedResource>` in the csproj). Loaded once → switching is instant, works offline, no HTTP call, no page reload.
- `UiStateService` holds the language, sets `CultureInfo` (`en-US` / `ar-EG` – Gregorian calendar; `ar-SA` would switch date pickers to Hijri), sets `<html lang dir>` via JS, and raises `Changed`.
- `AppComponentBase` subscribes to `Changed` and re-renders → every page and component updates at once.
- Layouts wrap everything in `<MudRTLProvider RightToLeft="@Ui.IsRtl">` so MudBlazor flips drawer, inputs, icons, pager. `MudPopoverProvider`, `MudDialogProvider` and `MudSnackbarProvider` must sit **inside** it, or dialogs, dropdowns and pickers stay LTR.
- Saved language is applied in `Program.cs` **before** the first render (no English flash).
- Standard API also available: `@inject IStringLocalizer L` → `@L["Key"]` (`JsonStringLocalizer`).
- `BlazorWebAssemblyLoadAllGlobalizationData=true` in the csproj: needed for `ar-EG` number/date formats after switching at runtime.

## Adding text
1. Add the key to **both** JSON files (keep the same order; English and Arabic).
2. Use `@T("MyKey")` in markup or `T("MyKey")` in code; with arguments: `T("ConfirmDelete", name)` and `"{0}"` in the JSON.
3. Enum labels: key pattern `<Prefix>_<EnumName>` e.g. `Status_Active`, `Scope_Team` → `T($"Status_{value}")`.
4. DB values that have Arabic + English columns: `N(x.NameAr, x.NameEn)`.
5. A missing key shows the key itself on screen – easy to spot.

Do NOT compute translated strings once and store them in fields (e.g. in `OnInitialized`) – they won't change when the language changes. Compute in markup or in a method/property called from markup.

## Arabic / RTL checklist
- Use logical CSS: `margin-inline-start/end`, `padding-inline-*`, `inset-inline-start/end`, `text-align:start`. Never `left/right`.
- Don't set `Anchor.End` for RTL: `Anchor.Start` already becomes the right side under `MudRTLProvider`.
- Back buttons: `Ui.IsRtl ? ArrowForward : ArrowBack`.
- Phones, emails, national IDs: `Class="ltr-input"` on the MudTextField; in tables wrap in `<span dir="ltr">`.
- Lists joined with Arabic comma `"، "` look right in both languages.
- Test: switch language on the page you changed; nothing should stay in the old language; nothing overlaps.
