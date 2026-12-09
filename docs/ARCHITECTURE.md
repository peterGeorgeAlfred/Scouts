# Architecture

## Projects
| Project | Role |
|---|---|
| `Scouts.Shared` | Contracts only (records/classes used by API and client). No logic except tiny helpers on `PagedQuery` / `PermissionsDto`. |
| `Scouts.Api` | ASP.NET Core Web API. Identity bearer tokens (`/identity/login`, `/identity/refresh` from `MapIdentityApi`). EF Core SQL Server. Static files for uploads (`wwwroot/uploads`). |
| `Scouts.Client` | Blazor WebAssembly PWA + MudBlazor. Talks to the API with a bearer token stored in `localStorage`. |
| `Scouts.Api.Tests` | xUnit – currently contract validation only. |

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
- DB is created by `EnsureCreatedAsync` in `DatabaseSeeder` (no migrations yet).

## API endpoints (all under `/api`, all `[Authorize]`)
Lists accept `page` (1-based), `pageSize` (max 200), `search` and return `PagedResult<T> { items, totalCount }`.

| Entity | Endpoints | Notes |
|---|---|---|
| auth | `GET auth/me`, `GET auth/permissions`, `GET auth/profile`, `POST auth/profile/image`, `POST auth/profile/birth-certificate` | permissions drives the client menu/buttons |
| groups | `GET groups`, `GET groups/{id}`, `POST`, `PUT {id}`, `DELETE {id}` | create/delete SuperAdmin only |
| sectors | `GET sectors?groupId=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | |
| teams | `GET teams?sectorId=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}` | body includes `GradeIds` |
| members | `GET members?teamId=&status=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST {id}/profile-image` | create with Email+TemporaryPassword also creates an account |
| leaders | `GET leaders`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `POST assignments`, `DELETE assignments/{id}`, `POST {id}/profile-image`, `POST {id}/birth-certificate` | assignments carry scope names |
| meetings | `GET meetings?teamId=&from=&to=`, `GET {id}`, `POST`, `PUT {id}`, `DELETE {id}`, `GET {id}/attendance`, `PUT {id}/attendance` | collected amount is mirrored to one BudgetTransaction |
| structure | `GET structure` | scoped tree for dropdowns + overview page |
| lookups | `GET lookups` | genders, grades, positions (client caches) |
| dashboard | `GET dashboard` | stats for teams in scope |
| promotions | `GET promotions/preview`, `POST promotions/execute` | needs a sector in scope |
| users | `GET users`, `DELETE users/{id}`, `DELETE users/{id}/roles/{role}` | SuperAdmin; protected account can't be deleted |

## Client pages
| Route | File | Kind |
|---|---|---|
| `/login` | Pages/Login.razor | EmptyLayout |
| `/dashboard`, `/structure`, `/profile`, `/promotions` | Pages/*.razor | read-mostly |
| `/groups` | Pages/Groups/Groups.razor + GroupDialog | list + dialog |
| `/sectors?groupId=` | Pages/Sectors/Sectors.razor + SectorDialog | list + dialog |
| `/teams?sectorId=` | Pages/Teams/Teams.razor + TeamDialog | list + dialog |
| `/members?teamId=`, `/members/new`, `/members/{id}` | Pages/Members/* | list + edit page |
| `/leaders`, `/leaders/new`, `/leaders/{id}` | Pages/Leaders/* | list + edit page (details, documents, assignments) |
| `/meetings?teamId=`, `/meetings/new`, `/meetings/{id}`, `/meetings/{id}/attendance` | Pages/Meetings/* | list + edit + attendance |

Rule of thumb: ≤ 6 fields → dialog; more fields or sub-sections → dedicated edit page.

## Shared client building blocks
- `AppComponentBase` – T(), N(), Text() for selects, SendAsync() (API call + snackbar), ConfirmDeleteAsync(), Require() (required-field check), auto re-render on language change.
- `PagedTable<TItem>` – search box (debounced), filter slot, server paging, empty/error states, localized pager.
- `PageHeader`, `RowActions` (edit/delete + extra buttons, `CanEdit/CanDelete`), `PersonCell` (avatar+name), `TeamSelect` (scoped team dropdown).
