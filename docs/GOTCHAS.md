# Gotchas (real bugs already hit in this project – don't repeat them)

## MudBlazor 9
| Trap | Symptom | Fix |
|---|---|---|
| `MudForm` renders its own `<form>` | Wrapping it in `<form @onsubmit>` + `ButtonType.Submit` → nested forms, browser posts natively, page reloads, handler never runs (login was broken by this) | One MudForm only, `ButtonType.Button` + `OnClick`; Enter via `OnKeyDown` (see Login.razor) |
| Providers outside `MudRTLProvider` | Arabic: dialog field labels and popovers stay LTR | Put Popover/Dialog/Snackbar providers inside `MudRTLProvider` (both layouts) |
| Fixed input line-height (`1.1876em`) and label `1.15rem` | Arabic letters clipped in fields | `html[lang="ar"]` overrides at the end of app.css |
| `MudSelect Class="..."` | Class lands on an INNER element, not the outer `.mud-select` box, so flex/width rules on it do nothing (filters would not sit side by side) | Size it from the parent: `.toolbar > .mud-select` (app.css) |
| `MudMenu` inside `MudTooltip` | Menu never opens (tooltip eats the click) | Don't wrap; put `title=` on the MudMenu |
| Removed/renamed parameters (`MudAvatar Image/Alt`, `MudChart InputData/InputLabels`, `MudGrid AlignItems`, `MudTextField AutoComplete`) | Build only WARNS `MUD0002`, the feature silently doesn't work (no photo, empty chart) | Treat MUD0002 as an error. Avatar: `<MudAvatar><MudImage Src=.. /></MudAvatar>`. Chart: `ChartSeries` + `ChartLabels`. Attributes for the inner input: `UserAttributes` |
| `MudSelect MultiSelection` | `SelectedValues` is `IReadOnlyCollection<T>` | declare the field with that type |
| `MudTable ServerData` | signature `Func<TableState, CancellationToken, Task<TableData<T>>>` | use `PagedTable<T>` – already done |
| State changed inside `ServerData` | MudTable re-renders only itself: the parent's error box never appeared ("No data yet" shown when the server was down) | call `StateHasChanged()` in the parent when its own state changes (done in PagedTable) |
| Conditional `EventCallback` in markup (`cond ? () => X() : default`) | CS1503 compile error | pass the callback always + a bool (`RowActions CanDelete=`) |
| `MudSelect T="int"` with value 0 | shows "0" | `ToStringFunc="@Text(...)"` (AppComponentBase) |

## Blazor
- A child component with **no parameters** doesn't re-render when the parent does → render it after data is ready (`@if (Perms.Loaded) { <NavMenu/> }`) or give it a parameter.
- Same component, different route (`/leaders/new` → `/leaders/5`): Blazor reuses the instance → `OnInitializedAsync` doesn't run again. Use `OnParametersSetAsync`.
- Translated text stored in a field at init time won't update on language change – compute it during render.
- After client changes the PWA service worker / browser cache can serve the old DLLs → hard reload, or unregister the service worker in DevTools.
- `dotnet build` while the client dev server (`dotnet run`) is running → the app hangs on the loading logo (the server keeps the old file list). Restart the client after building.

## EF Core / database
- **Schema changes need a migration** (`dotnet ef migrations add ...`, see CLAUDE.md rule 6). `EnsureCreated` is gone; a new property without a migration = "Invalid column name" at runtime.
- `dotnet ef` builds the API: stop a running API first (it locks `bin/`). The EF tools may warn they are older than the runtime: harmless.
- A relationship configured with `.WithMany()` while the principal has a collection navigation creates a **second shadow FK** (`MeetingId1`) and the navigation is always empty. Always name the navigation: `.WithMany(m => m.Attendance)`. (Fixed for Meeting/Attendance; old DBs still have an unused nullable `MeetingId1` column.)
- All FKs are `Restrict` → delete children (or soft-delete) first. `BudgetTransaction.MeetingId` is `NoAction`: delete transactions before the meeting.
- `IReadOnlyList<int>.Contains(x)` inside LINQ-to-EF is fine (translated to `IN` / OPENJSON).

## Identity / auth
- Bearer tokens carry roles from login time → don't use role attributes for leader features (PERMISSIONS.md).
- Bearer tokens expire after ~1 hour. `ApiHttpHandler` refreshes on 401 and resends; don't add your own refresh logic.
- Never clear the tokens on a network error: that signed everyone out whenever the server was down. Only a 401 after a failed refresh means "signed out".
- The protected SuperAdmin account is restored on every startup and can't be deleted / demoted / have its email changed.

## Local dev
- Port 5081 may be used by another local project → run the API with `--urls https://localhost:7081`.
- The push to GitHub needs credentials of the repo owner account (a different logged-in GitHub account gets 403).
