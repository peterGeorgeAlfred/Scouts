using MudBlazor;
using Scouts.Web.Client.Services;

namespace Scouts.Web.Client.Layout;

/// <summary>One menu destination. <see cref="InBottomBar"/> = one of the (max 4) thumb-reach shortcuts on phones.</summary>
public sealed record NavItem(string Href, string Icon, string TextKey, bool InBottomBar = false);

/// <summary>
/// THE list of menu pages, used by the desktop drawer (NavMenu) AND the phone bottom bar + "More" sheet (BottomNav),
/// so both menus always show the same pages. Add a new page here once.
/// Visibility comes from the user's PERMISSIONS (scope), not roles: a newly assigned leader sees the items at once.
/// The API enforces the same rules (docs/PERMISSIONS.md).
/// Keep at most 4 items with InBottomBar = true, the bar also holds "More".
/// </summary>
public static class NavItems
{
    public static IReadOnlyList<NavItem> For(PermissionService perms)
    {
        var p = perms.Current;
        var items = new List<NavItem>();
        if (perms.IsAnyLeader)
        {
            items.Add(new("dashboard", Icons.Material.Filled.Dashboard, "Dashboard", InBottomBar: true));
            items.Add(new("structure", Icons.Material.Filled.AccountTree, "Structure"));
            if (p.HasFullAccess || p.GroupIds.Count > 0) items.Add(new("groups", Icons.Material.Filled.Flag, "Groups"));
            if (p.HasFullAccess || p.SectorIds.Count > 0) items.Add(new("sectors", Icons.Material.Filled.Workspaces, "Sectors"));
            items.Add(new("teams", Icons.Material.Filled.Diversity3, "Teams", InBottomBar: true));
            items.Add(new("members", Icons.Material.Filled.Groups, "Members", InBottomBar: true));
            items.Add(new("meetings", Icons.Material.Filled.EventAvailable, "Meetings", InBottomBar: true));
            items.Add(new("leaders", Icons.Material.Filled.SupervisorAccount, "Leaders"));
            if (p.CanCreateTeams) items.Add(new("promotions", Icons.Material.Filled.TrendingUp, "Promotions"));
            if (p.CanManageUsers) // SuperAdmin only: users & roles, system activity
            {
                items.Add(new("users", Icons.Material.Filled.ManageAccounts, "Users"));
                items.Add(new("activity", Icons.Material.Filled.ReceiptLong, "ActionLog"));
                items.Add(new("audit", Icons.Material.Filled.History, "AuditTrail"));
            }
        }
        // Members (non-leaders) only have their profile: give it a bottom-bar slot.
        items.Add(new("profile", Icons.Material.Filled.AccountCircle, "Profile", InBottomBar: !perms.IsAnyLeader));
        return items;
    }
}
