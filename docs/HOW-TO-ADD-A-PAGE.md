# Recipe: add a new entity with a full CRUD page

Follow the existing **Groups** (small, dialog) or **Members** (big, edit page) code as the template – copy, rename, adjust.
Example below: `Badge` belonging to a `Team`.

## 1. Entity (only if the table is new – then add a migration: CLAUDE.md rule 6)
`src/Scouts.Api/Data/AppDbContext.cs`
```csharp
public sealed class Badge : EntityBase { public int TeamId { get; set; } public Team Team { get; set; } = null!; public string NameAr { get; set; } = ""; public string NameEn { get; set; } = ""; }
public DbSet<Badge> Badges => Set<Badge>();
```

## 2. Contracts – `src/Scouts.Shared/Contracts.cs`
```csharp
public sealed record BadgeDto(int Id, int TeamId, string TeamNameAr, string TeamNameEn, string NameAr, string NameEn);
public sealed class BadgeRequest
{
    [Range(1, int.MaxValue)] public int TeamId { get; set; }
    [Required, MaxLength(150)] public string NameAr { get; set; } = "";
    [Required, MaxLength(150)] public string NameEn { get; set; } = "";
}
```

## 3. Controller – `src/Scouts.Api/Controllers/BadgesController.cs`
Copy `GroupsController`/`TeamsController`. Mandatory parts:
- `[ApiController, Route("api/badges"), Authorize]` (no Roles – see PERMISSIONS.md).
- `GET` with `[FromQuery] PagedQuery q` + optional filters → filter by scope → `if (q.Term is { } t) ...Contains(t)` → `OrderBy` → `.Select(Map).ToPagedAsync(q, ct)`.
- `GET {id}`, `POST` (return `Created(..., id)`), `PUT {id}` (NoContent), `DELETE {id}` (NoContent / Conflict when it has children).
- Every write: `if (!await access.CanAccessTeamAsync(teamId, ct)) return Forbid();` for current AND new owner.
- `private static readonly Expression<Func<Badge, BadgeDto>> Map = x => new BadgeDto(...)` and `private static void Apply(Badge x, BadgeRequest r)` with `.Trim()`.

## 4. Translations – both `Resources/en.json` and `Resources/ar.json`
`"Badges"`, `"BadgesSubtitle"`, `"AddBadge"`, `"EditBadge"` (+ any field labels not already present).

## 5. List page – `src/Scouts.Client/Pages/Badges/Badges.razor`
```razor
@page "/badges"
@attribute [Authorize]
<PageHeader Title="@T("Badges")" Subtitle="@T("BadgesSubtitle")" AddText="@T("AddBadge")" OnAdd="() => Edit(null)" CanAdd="P.CanWorkWithMembers" />
<PagedTable @ref="_table" TItem="BadgeDto" Load="@(q => Api.PagedAsync<BadgeDto>("api/badges", q, ("teamId", TeamId)))">
    <Filters><TeamSelect Value="TeamId" ValueChanged="TeamChanged" Clearable="true" Margin="Margin.Dense" Class="filter-select" /></Filters>
    <Header><MudTh>@T("Name")</MudTh><MudTh>@T("Team")</MudTh><MudTh></MudTh></Header>
    <Row>
        <MudTd DataLabel="@T("Name")" Class="cell-title">@N(context.NameAr, context.NameEn)</MudTd>
        <MudTd DataLabel="@T("Team")">@N(context.TeamNameAr, context.TeamNameEn)</MudTd>
        <MudTd Class="cell-actions"><RowActions OnEdit="() => Edit(context)" OnDelete="() => Delete(context)" CanDelete="P.CanManageTeam(context.TeamId)" /></MudTd>
    </Row>
</PagedTable>
@code {
    [SupplyParameterFromQuery] public int? TeamId { get; set; }
    private PagedTable<BadgeDto>? _table;
    private async Task TeamChanged(int? id) { TeamId = id; await _table!.ReloadAsync(); }
    private async Task Edit(BadgeDto? item)
    {
        var dialog = await Dialogs.ShowAsync<BadgeDialog>(T(item is null ? "AddBadge" : "EditBadge"), new DialogParameters<BadgeDialog> { { x => x.Item, item } });
        if (await dialog.Result is { Canceled: false }) await _table!.ReloadAsync();
    }
    private async Task Delete(BadgeDto item)
    {
        if (!await ConfirmDeleteAsync(N(item.NameAr, item.NameEn))) return;
        if (await SendAsync(() => Api.DeleteAsync($"api/badges/{item.Id}"), "Deleted")) await _table!.ReloadAsync();
    }
}
```
**Mobile first** (phones < 960px: rows become cards, no drawer, bottom bar):
- Always put `DataLabel` on `MudTd` (the card shows it as the row label).
- `Class="cell-title"` on the main cell (card heading, no label), `Class="cell-actions"` on the `RowActions` cell (bottom of the card, no label), `Class="cell-block"` for wide values (chips, progress bars, inputs: label above value).
- The create button goes in `PageHeader` (`AddText` + `OnAdd` or `AddHref`, condition in `CanAdd`): filled header button on every screen size (full width under the title on phones). Don't put it in `ChildContent`, and don't add floating buttons: the hosting's ad bar can cover anything pinned to the bottom.
- Anything you pin to the bottom yourself (`position:fixed`/`sticky; bottom:`) must add `var(--host-inset-b)` (room for the host's ad bar, config `Ui:BottomInsetPx`), like `.bottom-nav` and `.form-actions` in `app.css`.
- Tables outside `PagedTable`: `Breakpoint="Breakpoint.Sm"` and `Elevation="0"` (Sm everywhere, so all pages switch to cards at the same width).

## 6. Form – dialog (copy `Pages/Groups/GroupDialog.razor`) or page (copy `Pages/Members/MemberEdit.razor`)
- Mobile: `MudItem xs="12"` first (one column on phones), then `md=`. Dialogs automatically open as bottom sheets on phones (CSS).
- Page forms: `<PageHeader ... BackHref="badges" />` (no Back button), and Save/Cancel in `<div class="form-actions">` (Cancel first, Save last – sticky bar above the bottom bar on phones).
- Phone keyboards: `InputType.Telephone` for phones, `InputType.Email` for emails, `UserAttributes` with `inputmode=numeric` for IDs, `autocomplete=new-password` for passwords you set for someone else.
- Dialog: `[CascadingParameter] IMudDialogInstance Dialog`, `[Parameter] BadgeDto? Item`, `Require(...)` then `SendAsync(() => Item is null ? Api.PostAsync(...) : Api.PutAsync(...))`, then `Dialog.Close(DialogResult.Ok(true))`.
- Page: routes `/badges/new` and `/badges/{Id:int}`. If you navigate from `/new` to `/{id}` after create, load in `OnParametersSetAsync` (component is reused).
- int dropdowns: add `ToStringFunc="@Text(items, x => x.Id, x => N(x.NameAr, x.NameEn))"` so an empty value shows "" not "0".
- Dates: MudDatePicker binds `DateTime?` → convert with `DateOnly.FromDateTime(...)` / `ToDateTime(TimeOnly.MinValue)`.

## 7. Menu – `src/Scouts.Client/Layout/NavItems.cs`
Add one `NavItem` inside the right permission `if`. It then appears in the desktop drawer (NavMenu) and in the phone "More" sheet (BottomNav).
Set `InBottomBar: true` only for a top-4 daily page (the bar has room for 4 + "More").

## 8. Verify
`dotnet build Scouts.sln` (0 errors, no new MUD0002), run both apps, test create/edit/delete/search/paging in **Arabic and English**, at **phone width (~390px) and desktop**, and as a team leader (not only SuperAdmin). Add the endpoint to `docs/ARCHITECTURE.md`.
