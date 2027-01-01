# Architecture

## Projects
| Project | Role |
|---|---|
| `Scouts.Shared` | Contracts only (records/classes used by API and client). No logic except tiny helpers on `PagedQuery` / `PermissionsDto`. |
| `Scouts.Api` | ASP.NET Core Web API. Identity bearer tokens (`/identity/login`, `/identity/refresh` from `MapIdentityApi`). EF Core SQL Server. Static files for uploads (`wwwroot/uploads`). |
| `Scouts.Client` | Blazor WebAssembly PWA + MudBlazor. Talks to the API with a bearer token stored in `localStorage`. |
| `Scouts.Api.Tests` | xUnit – currently contract validation only. |
| `Scouts.Web` | **Single-project host**: a copy of Api + Client + Shared in ONE project (Blazor Server). One publish serves `/api`, `/identity`, `/health` and the pages. See below. |

## Single-project host (Scouts.Web)
`src/Scouts.Web` was copied from the three projects above (namespaces `Scouts.Api` → `Scouts.Web`, `Scouts.Client` → `Scouts.Web.Client`; DTOs kept in namespace `Scouts.Shared`). Layout: server code at the root (`Controllers/`, `Data/` incl. migrations, `Services/`), UI in `Client/` (same `Components/`, `Layout/`, `Pages/`, `Resources/`, `Services/`), DTOs in `Shared/Contracts.cs`. Run: `dotnet run --project src/Scouts.Web --launch-profile https` → https://localhost:7083. Publish: `dotnet publish src/Scouts.Web -c Release`.

**Scouts.Web targets .NET 9** (the other projects stay on .NET 10). `Scouts.Web.csproj` overrides `TargetFramework` (net9.0), pins the Microsoft packages with `VersionOverride="9.0.x"`, and sets `LangVersion` 13. When copying code from Api/Client, leave out .NET 10-only APIs. Already replaced: `Router.NotFoundPage` became a `<NotFound>` block in `Routes.razor`, and `UseStatusCodePagesWithReExecute` lost its `createScopeForStatusCodePages` argument. Migrations created with EF 10 run fine on EF 9. Create new migrations from this project with the EF 9 tools.

How it works and why:
- **Interactive Server, prerender off** (`Client/App.razor` = host page, was `index.html`; `Client/Routes.razor` = router, was `App.razor`). Prerender is off because pages read the token/language from `localStorage` through JS before their first render.
- **Pages still call the API over HTTP** (`ApiClient` → this same app's `/api`, from the server). Permission checks therefore stay only in the controllers (`ScopeAccessService`), and the same API keeps serving other clients. Base address = the URL the browser opened; set `Api:InternalBaseUrl` (e.g. `http://localhost:5000/`) if the server cannot reach its own public URL behind a proxy.
- **Scoped = per circuit (browser tab)**, not per app. Never put per-user state in `static` fields. Culture is per user: `CultureCircuitHandler` applies `UiStateService.Culture` on every circuit activity (never `CultureInfo.DefaultThread*`). `ApiErrors.Translate` reads the current culture for the same reason.
- **Real client IP in the action log**: the UI's own API calls carry a per-process secret header + the browser's IP/User-Agent (`Services/InternalCall.cs`, captured in `App.razor` → `Routes.razor` → `CircuitClient`). `InternalCallMiddleware` (first middleware) trusts the IP only when the secret matches. Internal calls also skip the HTTPS redirect, because following a redirect would drop the bearer header.
- **Action log** records only `/api/*` and `/identity/*` here. Pages, `/_blazor` (SignalR), static files and `/health` are not logged.
- **Page endpoints are `AllowAnonymous()`** in `Program.cs`. The page request carries no bearer token, so `AuthorizeRouteView` enforces sign-in inside the circuit, and the API protects every piece of data.
- **404**: unknown API paths return ProblemDetails JSON. Unknown page URLs are re-executed to `Client/Pages/NotFound.razor` (`/not-found`); `UseRouting()` must stay after the status-code middleware for this to work.
- **No offline PWA**: Blazor Server needs the connection. `wwwroot/service-worker.js` is a kill switch that removes the old WASM service worker from browsers that installed it. When the server stops, Blazor's own reconnect dialog appears; the `ServerStatus` banner still covers "database down" (503).
- **Hosting ad bar**: the free hosting plan shows a ~70px ad bar over the bottom of every page. `Ui:BottomInsetPx` (appsettings.json = 70, Development = 0) becomes the CSS variable `--host-inset-b` (written by `Client/App.razor`), and everything pinned to the bottom sits above it. On a plan without ads, set it to 0 in appsettings.json on the server, or set the environment variable `Ui__BottomInsetPx=0`. No rebuild is needed; restart the app. The old WASM client reads the same key from `wwwroot/appsettings*.json` (Production = 70) in `Program.cs`.
- **Uploads** go to `src/Scouts.Web/wwwroot/uploads`. When moving from the old API, copy the existing files from `src/Scouts.Api/wwwroot/uploads`.

## Request flow
```
Page (inherits AppComponentBase)
  -> ApiClient (HttpClient + AuthHeaderHandler adds Bearer token)
    -> Controller [Authorize]
      -> ScopeAccessService.GetAsync()   // what this user may manage (cached per request)
      -> EF query filtered by scope -> projection (Mappings / static Map) -> PagedResult<T>
```

## Data model (Data/AppDbContext.cs)
```
ScoutGroup 1─* Sector 1─* Team 1─* Member
Team *─* AcademicGrade        (TeamGrade: grades allowed in a team; used by promotions)
Leader 1─* LeaderAssignment   (ScopeType Group|Sector|Team + ScopeId + LeadershipPosition)
ApplicationUser (Identity) -> LeaderId? | MemberId?   (an account is a leader OR a member OR admin)
Meeting (per Team) 1─* AttendanceRecord (per Member)
BudgetTransaction (Income/Expense/Transfer, per Team + Leader, optional MeetingId)
PromotionRun 1─* MemberGradeHistory
Lookups: Gender, AcademicGrade (ordered, NextGradeId chain), LeadershipPosition (RoleName + ScopeType)
```
- Soft delete: Group/Sector/Team/Leader use `IsActive=false`. Members: hard delete if no history, else `Status=Inactive` (API returns 200 "archived").
- All FKs are `Restrict` except Meeting → Attendance (`Cascade`).
- Schema = EF migrations in `Data/Migrations`, applied at startup by `DatabaseSeeder.MigrateAsync` (pre-migration databases are baselined at `InitialCreate` automatically).
- `AuditEntries` (audit trail) and `ActionLogs` (action log): no FKs to users on purpose (history survives deleting a user).

## API endpoints (all under `/api`, all `[Authorize]`)
Lists accept `page` (1-based), `pageSize` (max 200), `search` and return `PagedResult<T> { items, totalCount }`.

| Entity | Endpoints | Notes |
|---|---|---|
| auth | `GET auth/me`, `GET auth/permissions`, `GET auth/profile`, `POST auth/profile/image`, `POST auth/profile/birth-certificate` | permissions drives the client menu/buttons |
| groups | `GET groups`, `GET groups/{id}`, `POST`, `PUT {id}`, `DELETE {id}` | create/delete: full access only (SuperAdmin or Admin) |
| sectors | `GET sectors?groupId=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | |
| teams | `GET teams?sectorId=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | body includes `GradeIds` |
| members | `GET members?teamId=&status=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/profile-image` | create with Email+TemporaryPassword also creates an account |
| leaders | `GET leaders`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST assignments`, `DELETE assignments/{id}`, `POST {id}/profile-image`, `POST {id}/birth-certificate` | assignments carry scope names |
| meetings | `GET meetings?teamId=&from=&to=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `GET {id}/attendance`, `PUT {id}/attendance` | collected amount is mirrored to one BudgetTransaction |
| structure | `GET structure` | scoped tree for dropdowns + overview page |
| lookups | `GET lookups` | genders, grades, positions (client caches) |
| dashboard | `GET dashboard` | stats for teams in scope |
| promotions | `GET promotions/preview`, `POST promotions/execute` | needs a sector in scope |
| users | `GET users?role=`, `GET users/roles`, `POST users`, `PUT users/{id}/roles`, `POST users/{id}/lock`, `POST users/{id}/unlock`, `POST users/{id}/reset-password`, `DELETE users/{id}` | SuperAdmin only (policy `ManageUsers`); see PERMISSIONS.md for the safety rules |
| audit | `GET audit?entityType=&action=&from=&to=&traceId=`, `GET audit/entity-types` | audit trail, read-only, SuperAdmin only |
| activity | `GET activity?method=&outcome=&from=&to=&traceId=`, `GET activity/summary` | action log, read-only, SuperAdmin only. outcome = success, failed, signins, failedsignins |

## Client pages
| Route | File | Kind |
|---|---|---|
| `/login` | Pages/Login.razor | EmptyLayout |
| `/dashboard`, `/structure`, `/profile`, `/promotions` | Pages/*.razor | read-mostly |
| `/users` | Pages/Users/Users.razor + UserDialog, UserRolesDialog, ResetPasswordDialog | SuperAdmin only: accounts, roles, lock, reset password |
| `/activity?traceId=` | Pages/SystemActivity/ActionLog.razor + ActionLogDetailsDialog | SuperAdmin only: every request |
| `/audit?traceId=` | Pages/SystemActivity/AuditTrail.razor + AuditDetailsDialog | SuperAdmin only: every data change |
| `/groups` | Pages/Groups/Groups.razor + GroupDialog | list + dialog |
| `/sectors?groupId=` | Pages/Sectors/Sectors.razor + SectorDialog | list + dialog |
| `/teams?sectorId=` | Pages/Teams/Teams.razor + TeamDialog | list + dialog |
| `/members?teamId=`, `/members/new`, `/members/{id}` | Pages/Members/* | list + edit page |
| `/leaders`, `/leaders/new`, `/leaders/{id}` | Pages/Leaders/* | list + edit page (details, documents, assignments) |
| `/meetings?teamId=`, `/meetings/new`, `/meetings/{id}`, `/meetings/{id}/attendance` | Pages/Meetings/* | list + edit + attendance |

Rule of thumb: ≤ 6 fields → dialog; more fields or sub-sections → dedicated edit page.

## Shared client building blocks
- `AppComponentBase` – T(), N(), Text() for selects, SendAsync() (API call + snackbar, never throws), ErrorText(ex) (friendly text for a catch), ConfirmDeleteAsync(), Require() (required-field check), auto re-render on language change.
- `PagedTable<TItem>` – search box (debounced), filter slot, server paging, empty/error states, localized pager.
- `PageHeader`, `RowActions` (edit/delete + extra buttons, `CanEdit/CanDelete`), `PersonCell` (avatar+name), `TeamSelect` (scoped team dropdown).

## Error handling (global – don't add per-page plumbing)
Goal: the user never sees a raw exception, a stack trace, an HTML error page or Blazor's yellow "unhandled error" bar; every message is translated (en/ar).

**API** – `Services/GlobalExceptionHandler.cs` (+ `AddProblemDetails`, `UseExceptionHandler`, `UseStatusCodePages` in Program.cs):
every error is ProblemDetails JSON. DB unreachable → 503, `DbUpdateException` → 409, bad body → 400, anything else → 500 (logged). No stack traces; `Detail` only in Development. `GET /health` is healthy only when the DB answers.

**Client** – all in `Services/`, wired in Program.cs:
| Piece | Job |
|---|---|
| `ApiHttpHandler` | the HttpClient pipeline: bearer token, 30s timeout (2 min uploads), detects "server unreachable" → throws `ServerUnavailableException`, refreshes the token on 401 and resends once |
| `ServerStatus` | online/offline; pings `/health` (3, 5, 10, then every 15s) while offline; tells "no internet" from "server down" |
| `TokenRefresher` | single-flight `identity/refresh`; rejected → `SessionExpired` → MainLayout signs out → `login?expired=true` |
| `ApiErrors` | `ReadAsync(response)` / `Describe(exception)` → translated friendly text (keys `Error_*`, `SessionExpired`, `Forbidden`) |
| `ServerStatusBanner` (Components) | banner in both layouts while offline + "Retry now"; "Connection restored" snackbar |
| `ErrorBoundary` + `ErrorView` (layouts) | a page that throws shows a friendly card with "Try again"; recovered on navigation and when the connection returns |
| `#blazor-error-ui` (index.html) | last resort only, bilingual |

Rules for pages:
- Calls that change data: `await SendAsync(() => Api.PostAsync(...))` – never throws, shows the right message.
- Your own `catch`: `catch (Exception ex) { Snackbar.Add(ErrorText(ex), Severity.Error); }` (or set a `_loadFailed` flag and show `LoadFailed` + Retry). Never show `ex.Message`.
- Non-success response you handle yourself: `await ApiErrors.ReadAsync(response)`.
- Only a real 401 (after the refresh failed) signs the user out. Server down keeps the tokens and uses the cached user (`currentUser` in localStorage), so the app still opens offline; MainLayout reloads permissions + page when the connection is restored.

## Audit trail & action log (automatic – SuperAdmin pages `/audit`, `/activity`)
| | Audit trail (`AuditEntries`) | Action log (`ActionLogs`) |
|---|---|---|
| What | every data change: Created / Updated / Deleted, field-by-field old → new | every API request: who, what, result, duration, IP, device |
| Written by | `AppDbContext.SaveChangesAsync` → `Services/Audit/AuditCollector.cs` (same save; Identity's UserManager and the seeder included) | `ActionLogMiddleware` (outermost) → `ActionLogQueue` → `ActionLogWriter` (background, batches every ~2 s) |
| Who | signed-in user's id + e-mail; null = "System" (startup, background) | user, or the e-mail typed at sign-in (failed sign-ins) |
| Never stored | password hash, security/concurrency stamps, tokens, failed-login counter, Identity token rows | request/response bodies, passwords |
| Not recorded | changes that change nothing; CreatedAtUtc/UpdatedAtUtc | OPTIONS, `/health`, `/uploads`, `/openapi` |
| Retention | forever | forever, or `Audit:ActionLogRetentionDays` in appsettings (daily cleanup) |

- **TraceId** (= `HttpContext.TraceIdentifier`) is on both: the action log shows "N data changes" for a request and opens the audit trail filtered to it, and back.
- If writing the audit rows fails after the data was saved, the error is logged and the request still succeeds (losing an audit row beats failing a request that already changed data). Inside an outer transaction they are written in it.
- Neither table can be edited or deleted through the API. Field names are the C# property names on purpose (exact, the same in both languages); record types and actions are translated (`Entity_*`, `AuditAction_*`).
- The IP is the direct connection's. Behind a reverse proxy, add `UseForwardedHeaders` first or every row shows the proxy's IP.
