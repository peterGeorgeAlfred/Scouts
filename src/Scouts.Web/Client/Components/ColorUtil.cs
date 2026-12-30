namespace Scouts.Web.Client.Components;

/// <summary>The API accepts colours as "#RRGGBB" only; MudColorPicker may return "#rrggbbaa".</summary>
public static class ColorUtil
{
    public static string ToHex6(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.StartsWith('#') || value.Length < 7) return "#2E7D32";
        return value[..7].ToUpperInvariant();
    }
}
