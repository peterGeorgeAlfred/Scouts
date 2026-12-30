using Scouts.Shared;

namespace Scouts.Web.Client.Services;

/// <summary>
/// The signed-in user's name + photo (GET api/auth/profile), shared by the app bar (UserBadge) and pages that change it.
/// Call RefreshAsync after changing your own name/photo; Reset on login/logout so the previous user is never shown.
/// </summary>
public sealed class ProfileService(ApiClient api)
{
    public CurrentProfileDto? Current { get; private set; }
    public event Action? Changed;

    public async Task RefreshAsync()
    {
        try { Current = await api.GetProfileAsync(); }
        catch (Exception) { return; } // keep what is shown; the badge is not critical
        Changed?.Invoke();
    }

    public void Reset() { Current = null; Changed?.Invoke(); }
}
