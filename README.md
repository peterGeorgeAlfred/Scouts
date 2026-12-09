# Scouts

A small, organized bilingual scout-group management system built with **.NET 10**, **Blazor WebAssembly PWA**, **MudBlazor**, **ASP.NET Core Identity**, **ASP.NET Core Web API**, **EF Core**, and **SQL Server**.

## Documentation

Start with `CLAUDE.md` (rules and commands), then `docs/` – ARCHITECTURE, PERMISSIONS, LOCALIZATION, HOW-TO-ADD-A-PAGE, GOTCHAS, ROADMAP.

## Architecture decision

The solution uses a **standalone Blazor WebAssembly PWA** for the UI and a separate ASP.NET Core API.

This was selected instead of Interactive Server/Auto render modes because the required outcome is an installable browser application. The WASM client gives a predictable PWA shell, static asset caching, and simple deployment. Authentication, authorization, SQL access, uploads, promotion rules, and reporting remain on the API and are never trusted to the browser.

The PWA caches the application shell. API and Identity requests are deliberately network-only, so stale or confidential operational data is not stored by the service worker.

## Projects

- `src/Scouts.Client`: installable Blazor WebAssembly PWA and MudBlazor UI.
- `src/Scouts.Api`: Identity bearer endpoints, scoped Web API, uploads, EF Core, and SQL Server.
- `src/Scouts.Shared`: request/response contracts, enums, and role constants.
- `tests/Scouts.Api.Tests`: basic contract and role tests.

## Implemented scope

- Hierarchy: Group → Sector → Team → Members.
- Arabic and English names, automatic RTL/LTR, and saved light/dark theme.
- Teams with color, default gender, and allowed ordered academic grades.
- Leaders and assistants through seeded lookup positions.
- Group, sector, and team assignments; each assignment synchronizes an ASP.NET Core Identity role.
- Scope-based authorization (`ScopeAccessService`): a leader assigned to a group/sector/team can manage everything inside it immediately (members, meetings, attendance). See `docs/PERMISSIONS.md`.
- Individual pages with search, server paging and create/edit/delete for groups, sectors, teams, members, leaders and meetings.
- Member profile: names, mobile, email, national ID, address, birth/join dates, grade, gender, guardian, emergency contact, medical notes, status, notes, and profile photo.
- Leader profile image and leader-only birth-certificate upload.
- Weekly meetings with date/time, scout/religious/cultural lessons, notes, amount collected, and responsible leader.
- Attendance statuses: Present, Absent, Excused, and Late. New meetings initialize active members as absent until attendance is recorded.
- Annual promotion preview and execution from Primary 1 through University 5, with immutable grade/team history.
- Dashboard: hierarchy counts, member/leader counts, attendance, team comparison, collection totals, balance held by leader, and frequently absent members.
- Identity API features: login, bearer tokens, refresh, registration, password reset, two-factor and account management endpoints provided by `MapIdentityApi`.
- Protected SuperAdmin seed and API safeguards against deleting the account or removing its SuperAdmin role.

## Roles and scope

Roles are intentionally simple:

`SuperAdmin`, `GroupLeader`, `GroupAssistant`, `SectorLeader`, `SectorAssistant`, `TeamLeader`, `TeamAssistant`, `Member`.

`LeaderAssignment` defines what a leader can manage; roles are kept in sync for information only (bearer-token role claims are stale until re-login), so API checks use scope, not roles.

## Seeded lookups

- Gender: Male, Female.
- Academic grades in order: Primary 1–6, Preparatory 1–3, Secondary 1–3, University 1–5.
- Leadership positions: group/sector/team leader and assistant.
- All Identity roles.

## Protected SuperAdmin

The protected account is:

`pgalfred2014@hotmail.com`

On every startup, the seeder restores `IsProtectedAccount`, disables lockout for this account, confirms its email, and restores the `SuperAdmin` role if required. Admin endpoints reject deleting it or removing `SuperAdmin`.

For Development only, the bootstrap password is:

`ChangeMe!2026#Scouts`

Change it immediately. Production deliberately has no password in `appsettings.json`; set it only for first startup:

```powershell
$env:Seed__SuperAdminPassword = "Use-A-Unique-Strong-Password!"
```

After the user is created, remove the environment variable.

## Database

The requested connection string is already configured:

```text
Server=TAH-LAP-EG36NP\SQLEXPRESS;Database=Scouts;Trusted_Connection=True;TrustServerCertificate=True;
```

`Trusted_Connection=True` uses the Windows identity of the API process. Run the API on the Windows machine that can access `TAH-LAP-EG36NP\SQLEXPRESS`, or replace the connection string for another host.

The starter uses `EnsureCreatedAsync` for zero-command first launch. Before long-term production evolution, create a baseline EF migration and replace `EnsureCreatedAsync` with `MigrateAsync`:

```powershell
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate --project src/Scouts.Api --startup-project src/Scouts.Api
dotnet ef database update --project src/Scouts.Api --startup-project src/Scouts.Api
```

## Run

Requirements: .NET SDK 10.0.x and SQL Server Express.

```powershell
dotnet restore Scouts.sln
dotnet run --project src/Scouts.Api
dotnet run --project src/Scouts.Client
```

Open `https://localhost:7082` (or the URL printed by the client), sign in, and use the browser's **Install app** action.

If the client or API URL changes, update:

- `src/Scouts.Client/wwwroot/appsettings.json`
- `src/Scouts.Api/appsettings.json` → `AllowedOrigins`

Both sites must use HTTPS outside local development for PWA installation and secure bearer transport.

## Production notes

1. Replace `DevelopmentEmailSender` with a real email sender before enabling password recovery for users.
2. Store `ConnectionStrings__DefaultConnection` and the bootstrap password in environment variables or a secret store.
3. Put the client and API behind the same HTTPS reverse proxy when possible; set `ApiBaseUrl` to that API origin.
4. Persist `wwwroot/uploads` on durable storage and add malware scanning if public uploads are allowed.
5. Run `dotnet test` and create an EF migration before deployment.
