# CLAUDE.md – instructions for AI assistants working on Scouts

Read this first. It is loaded automatically by Claude Code. Details live in `docs/`:

| File | Read it when you… |
|---|---|
| `docs/ARCHITECTURE.md` | need the big picture, data model, or the list of API endpoints |
| `docs/PERMISSIONS.md` | touch anything about who can see/do what (leaders, scopes) |
| `docs/LOCALIZATION.md` | add text, a page, or fix Arabic/RTL layout |
| `docs/HOW-TO-ADD-A-PAGE.md` | add a new entity / CRUD page (step-by-step recipe with code) |
| `docs/GOTCHAS.md` | something "should work" but doesn't (MudBlazor 9 traps found so far) |
| `docs/ROADMAP.md` | pick the next task; known gaps and review items |

## Stack (do not change without asking)
.NET 10 · Blazor WebAssembly PWA (`src/Scouts.Client`) · MudBlazor **9.14** · ASP.NET Core Web API + Identity bearer tokens (`src/Scouts.Api`) · EF Core 10 + SQL Server · shared DTOs (`src/Scouts.Shared/Contracts.cs`). Central package versions in `Directory.Packages.props`.

**Two copies of the app exist right now.** `src/Scouts.Web` is the single-project version: API + Blazor **Server** UI + DTOs in one publish, copied from Api/Client/Shared, and it targets **.NET 9** (packages pinned with `VersionOverride` in its csproj, no .NET 10-only APIs). A fix made in one copy must also be made in the other until the old projects are removed. Paths map 1:1: `Scouts.Api/X` → `Scouts.Web/X`, `Scouts.Client/X` → `Scouts.Web/Client/X`, `Scouts.Shared/Contracts.cs` → `Scouts.Web/Shared/Contracts.cs`. Server-side rules for the UI (no per-user statics, culture per circuit, internal API calls): `docs/ARCHITECTURE.md` "Single-project host".

## Commands
```powershell
dotnet build Scouts.sln                 # must end with 0 errors; also check there are no NEW "MUD0002" warnings (they are real bugs)
dotnet test Scouts.sln
dotnet run --project src/Scouts.Api --launch-profile https --urls https://localhost:7081   # API (port 5081 may be used by another local project)
dotnet run --project src/Scouts.Client --launch-profile https                             # UI on https://localhost:7082
dotnet run --project src/Scouts.Web --launch-profile https                                # single project (API + UI) on https://localhost:7083
dotnet publish src/Scouts.Web -c Release                                                   # one deployable folder (API + pages)
```
Dev login: the SuperAdmin from `src/Scouts.Api/appsettings.json` (`Seed:SuperAdminEmail`) with the password in `appsettings.Development.json`.
After changing client code, restart the client and hard-reload the browser (the PWA service worker caches the old build).

## Golden rules
1. **Permissions = scope, not roles.** API controllers use `[Authorize]` + `ScopeAccessService` checks. Never add `[Authorize(Roles = "...")]` (role claims in tokens are stale until the token expires). Full access (SuperAdmin or Admin role) = `p.HasFullAccess`; SuperAdmin-only (users & roles, audit trail, action log) = `[Authorize(Policy = AppPolicies.SuperAdminOnly)]` / `p.CanManageUsers`. Both are read from the DB per request. See `docs/PERMISSIONS.md`.
2. **Every list endpoint is paged**: `GET api/<entity>?page=&pageSize=&search=&<filters>` → `PagedResult<T>`; use `[FromQuery] PagedQuery q` + `.ToPagedAsync(q, ct)` (`Services/Mappings.cs`).
3. **Every page/component inherits `AppComponentBase`** (set in `_Imports.razor`). Use `T("Key")` for text and `N(ar, en)` for bilingual DB values. Do **not** `@inject UiStateService/ApiClient/ISnackbar` in pages – the base class already has `Ui, Api, Snackbar, Dialogs, Nav, Perms`.
4. **Every new text key goes in BOTH `Resources/en.json` and `Resources/ar.json`** (same key, same order). No hard-coded UI strings.
5. **RTL**: use logical CSS (`margin-inline-start`, `inset-inline-end`), never `left/right`. Phones/emails/IDs: add `Class="ltr-input"`. Don't flip anchors manually – `MudRTLProvider` in the layouts does it.
6. **Schema changes = EF migrations.** Change the entity/model, then `dotnet ef migrations add <Name> --project src/Scouts.Api -o Data/Migrations` (stop the running API first: it locks the build). Startup applies pending migrations (`DatabaseSeeder.MigrateAsync`); databases created before migrations were baselined automatically. Never go back to `EnsureCreated`.
7. Write short comments explaining *why* (rules, traps) at the top of each file/class – this codebase is maintained by different models; comments are the hand-off.
8. Keep DTO projections in one place (`Mappings.cs` or a static `Map` in the controller). `MemberDto` is only built in `Mappings.Member`.
9. **Mobile first.** Design for a 390px phone first, then widen. `app.css` base rules = phone, `min-width` queries for 600px/960px. Below 960px there is no drawer: `BottomNav` (4 shortcuts + "More" sheet) replaces it. Use `PageHeader AddText/AddHref|OnAdd` for the create button (header button on every size, full width on phones – no floating buttons), `BackHref` for back, `cell-title`/`cell-actions`/`cell-block` on `MudTd`, `.form-actions` for Save/Cancel. Menu pages are listed once in `Layout/NavItems.cs`. See `docs/HOW-TO-ADD-A-PAGE.md`. **Anything `position:fixed`/`sticky` at the bottom must add `var(--host-inset-b)`**: the free hosting puts a 70px ad bar over the page bottom (config `Ui:BottomInsetPx`; 0 = no ads).
10. **Errors are handled globally – never show raw exceptions.** API: `GlobalExceptionHandler` returns ProblemDetails. Client: `ApiHttpHandler` (server down, timeout, token refresh) + `ServerStatusBanner` + `ErrorBoundary`/`ErrorView` in the layouts. In pages use `SendAsync(...)` for changes and `ErrorText(ex)` / `ApiErrors.ReadAsync(response)` for messages (translated). See `docs/ARCHITECTURE.md` "Error handling".
11. **Everything is audited automatically – don't add logging code.** Every `SaveChangesAsync` writes the audit trail (old/new values, secrets excluded) and every request is in the action log. Never write to `AuditEntries`/`ActionLogs` by hand or offer edit/delete for them. New secret-like columns: add them to `AuditCollector.SkippedProperties`. See `docs/ARCHITECTURE.md` "Audit trail & action log".

## Folder map
```
src/Scouts.Shared/Contracts.cs        DTOs, requests (validation attrs), enums, PagedQuery/PagedResult, PermissionsDto
src/Scouts.Api/Controllers/           one controller per entity: Groups, Sectors, Teams, Members, Leaders, Meetings (+Auth, Dashboard, Lookups, Promotions, Structure, Users)
src/Scouts.Api/Services/              ScopeAccessService (permissions), SuperAdminPolicy, GlobalExceptionHandler, Mappings (projections + paging), FileStorageService, Audit/ (AuditCollector, ActionLogging)
src/Scouts.Api/Data/                  AppDbContext (entities + model config + audit on save), AuditModels, Migrations/, DatabaseSeeder (migrate, lookups, roles, protected SuperAdmin)
src/Scouts.Client/Components/         AppComponentBase, PagedTable<T>, PageHeader, RowActions, PersonCell, TeamSelect, ColorUtil
src/Scouts.Client/Layout/             MainLayout, EmptyLayout (login), NavItems (menu list), NavMenu (desktop), BottomNav (phones), LanguageSwitch, AppTheme
src/Scouts.Client/Pages/<Entity>/     <Entity>s.razor (list) + <Entity>Edit.razor (page) or <Entity>Dialog.razor (small forms)
src/Scouts.Client/Resources/          en.json / ar.json (embedded translations)
src/Scouts.Client/Services/           UiStateService (language/theme), ApiClient, PermissionService, AuthServices, JsonStringLocalizer
```

## Before you finish a task
- `dotnet build Scouts.sln` with 0 errors and no new MUD0002 warnings; `dotnet test`.
- Both languages: switch language on the page you changed – everything must change instantly, layout must look right in Arabic.
- Phone width: check the page at ~390px (DevTools device toolbar) – nothing hidden behind the bottom bar, buttons easy to tap.
- Update the relevant `docs/*.md` if you changed a rule, endpoint or pattern.
