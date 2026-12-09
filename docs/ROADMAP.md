# Roadmap / known gaps

Status after the "individual CRUD pages + scope permissions + localization" pass (2026-12-09).

## Done in that pass
- Translations: embedded JSON + `UiStateService` + `AppComponentBase` auto re-render; culture switch (ar-EG/en-US); `IStringLocalizer` adapter.
- Arabic UI: `MudRTLProvider`, Arabic-friendly font stack, logical CSS, LTR inputs for phones/emails, fixed language menu (was not opening).
- Individual pages with search + server paging + create/edit/delete: Groups, Sectors, Teams, Members, Leaders, Meetings (+ Attendance page). Structure page is now read-only overview.
- Scope-based permissions: an assigned sector/team leader can manage members, meetings, attendance of their scope immediately (`ScopeAccessService`).
- Bugs fixed: login nested-form reload, attendance counts always 0 (shadow FK), re-activated assignment didn't get its role, MudBlazor 9 removed parameters (profile photo, dashboard chart).

## Next (suggested order) – each page needs a "heavy review"
1. **EF migrations baseline**: `dotnet ef migrations add InitialCreate`, switch `EnsureCreatedAsync` → `MigrateAsync`. For existing DBs, create the baseline and mark it applied (insert into `__EFMigrationsHistory`). Required before ANY schema change.
2. **Per-page review** (UX + validation): Members (photo in edit page, grade filtered by team's allowed grades), Leaders (password reset by admin), Meetings (date range filter, show collector name in list), Attendance (mobile layout).
3. **Sorting** in `PagedTable` (add `SortBy/Desc` to `PagedQuery`, whitelist columns in each controller).
4. **Users admin page** (API exists: `api/users`) – list, lock/unlock, reset password.
5. **Budget page** (BudgetTransactions: expenses, transfers between leaders) – entity exists, no UI yet.
6. **Server-side validation messages in Arabic**: API returns English strings; map to keys or return error codes.
7. **Tests**: integration tests for `ScopeAccessService` rules (team leader cannot touch another team, assistant cannot assign, etc.).
8. Replace `DevelopmentEmailSender`, move secrets to env vars (see README "Production notes").

## Small known issues
- Team/sector names entered only in Arabic show Arabic in English mode (by design of `N()` fallback).
- The drawer content may sit tight against the page content on medium screens; check spacing on review.
