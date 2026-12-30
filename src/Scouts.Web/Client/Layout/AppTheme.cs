using MudBlazor;

namespace Scouts.Web.Client.Layout;

/// <summary>Single theme shared by both layouts. Arabic-friendly font first in the stack (Segoe UI / Tahoma render Arabic well on Windows/Android).</summary>
public static class AppTheme
{
    private static readonly string[] Fonts = ["Segoe UI", "Tahoma", "Cairo", "Noto Sans Arabic", "Roboto", "Arial", "sans-serif"];
    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight { Primary = "#176B3A", Secondary = "#D8A31A", Background = "#F6F8F6", AppbarBackground = "#176B3A" },
        PaletteDark = new PaletteDark { Primary = "#62C887", Secondary = "#F1C75B", Background = "#101613", Surface = "#17201B", AppbarBackground = "#132D1F" },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "12px" },
        Typography = new Typography { Default = new DefaultTypography { FontFamily = Fonts } }
    };
}
