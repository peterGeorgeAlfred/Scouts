using Microsoft.AspNetCore.Components;
using MudBlazor;
using Scouts.Web.Client.Services;
using Scouts.Shared;

namespace Scouts.Web.Client.Components;

/// <summary>
/// Base class for EVERY page/component (set in _Imports.razor with @inherits). Gives:
///  - T("Key") / T("Key", args) translations and N(ar, en) for bilingual DB values.
///  - Automatic re-render when language/theme changes (fixes "only the menu changed language").
///  - Api, Snackbar, Dialogs, Nav, Perms (permissions of the signed-in user).
///  - SendAsync(...) = call API + show success/error snackbar. ConfirmDeleteAsync(name) = yes/no dialog.
/// Do NOT add @inject for these in pages (they would hide the base properties).
/// Layouts inherit LayoutComponentBase instead and subscribe to Ui.Changed themselves.
/// </summary>
public abstract class AppComponentBase : ComponentBase, IDisposable
{
    [Inject] protected UiStateService Ui { get; set; } = default!;
    [Inject] protected ApiClient Api { get; set; } = default!;
    [Inject] protected ISnackbar Snackbar { get; set; } = default!;
    [Inject] protected IDialogService Dialogs { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;
    [Inject] protected PermissionService Perms { get; set; } = default!;

    private bool _subscribed;
    protected PermissionsDto P => Perms.Current;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!_subscribed) { Ui.Changed += OnUiChanged; _subscribed = true; }
        return base.SetParametersAsync(parameters);
    }

    private void OnUiChanged() => InvokeAsync(StateHasChanged);

    protected string T(string key) => Ui.T(key);
    protected string T(string key, params object[] args) => Ui.T(key, args);
    protected string N(string? ar, string? en) => Ui.N(ar, en);

    /// <summary>ToStringFunc for an int MudSelect: shows the item's text, and "" (not "0") when nothing is selected.
    /// Usage: ToStringFunc="@Text(_lookups?.Genders, x => x.Id, x => N(x.NameAr, x.NameEn))"</summary>
    protected static Func<int, string> Text<TItem>(IEnumerable<TItem>? items, Func<TItem, int> id, Func<TItem, string> text) =>
        v => items?.Where(i => id(i) == v).Select(text).FirstOrDefault() ?? "";

    /// <summary>Runs an API call. Shows "Saved" (or <paramref name="successKey"/>) or a friendly, translated error
    /// (ApiErrors: server down, timeout, forbidden, validation text...). Never throws. Returns true on success.</summary>
    protected async Task<bool> SendAsync(Func<Task<HttpResponseMessage>> call, string? successKey = "Saved")
    {
        try
        {
            using var response = await call();
            if (response.IsSuccessStatusCode)
            {
                if (successKey is not null) Snackbar.Add(T(successKey), Severity.Success);
                return true;
            }
            Snackbar.Add(await ApiErrors.ReadAsync(response), Severity.Error);
        }
        catch (Exception ex) { Snackbar.Add(ApiErrors.Describe(ex), Severity.Error); }
        return false;
    }

    /// <summary>Friendly, translated text for an exception (use in a page's own catch blocks).</summary>
    protected static string ErrorText(Exception exception) => ApiErrors.Describe(exception);

    protected async Task<bool> ConfirmDeleteAsync(string itemName) =>
        await Dialogs.ShowMessageBoxAsync(T("ConfirmDeleteTitle"), T("ConfirmDelete", itemName), yesText: T("Delete"), cancelText: T("Cancel")) == true;

    /// <summary>Shows a snackbar listing required fields that are empty. Returns true when all are filled.</summary>
    protected bool Require(params (bool Missing, string LabelKey)[] fields)
    {
        var missing = fields.Where(f => f.Missing).Select(f => T("FieldRequired", T(f.LabelKey))).ToList();
        if (missing.Count > 0) Snackbar.Add(string.Join(" ", missing), Severity.Warning);
        return missing.Count == 0;
    }

    public virtual void Dispose()
    {
        if (_subscribed) Ui.Changed -= OnUiChanged;
        GC.SuppressFinalize(this);
    }
}
