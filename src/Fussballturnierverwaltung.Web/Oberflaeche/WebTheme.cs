using MudBlazor;

namespace Fussballturnierverwaltung.Web.Oberflaeche;

/// <summary>Farben und Schrift der Web-Oberfläche (#794), nach dem Mockup aus #794. Die Farben stehen nur hier:
/// MudBlazor legt sie als CSS-Variablen (<c>--mud-palette-…</c>) ab, und auch die eigenen Stile der Shell
/// (<c>wwwroot/app.css</c>) lesen sie von dort.</summary>
public static class WebTheme
{
    private static readonly string[] _schrift = ["Roboto", "Segoe UI", "system-ui", "sans-serif"];

    public static MudTheme Erstellen() => new()
    {
        PaletteLight = Hell(),
        PaletteDark = Dunkel(),
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = _schrift, FontSize = "14px" },
            // Keine Großbuchstaben auf Knöpfen (Mockup, wie WinUI)
            Button = new ButtonTypography { FontFamily = _schrift, TextTransform = "none", FontWeight = "500" },
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "6px" },
    };

    private static PaletteLight Hell() => new()
    {
        Primary = "#2e6b47",
        PrimaryContrastText = "#ffffff",
        Background = "#f4f6f3",
        Surface = "#ffffff",
        AppbarBackground = "#ffffff",
        AppbarText = "#1b1f1c",
        DrawerBackground = "#1e4d33",
        DrawerText = "#eef4f0",
        TextPrimary = "#1b1f1c",
        TextSecondary = "#56605a",
        LinesDefault = "#d5dbd6",
        LinesInputs = "#d5dbd6",
        Divider = "#d5dbd6",
        Error = "#b3261e",
    };

    private static PaletteDark Dunkel() => new()
    {
        Primary = "#7cc49a",
        PrimaryContrastText = "#0d1f15",
        Background = "#121513",
        Surface = "#1b201d",
        AppbarBackground = "#1b201d",
        AppbarText = "#e4e8e5",
        DrawerBackground = "#0f2a1c",
        DrawerText = "#dbe7df",
        TextPrimary = "#e4e8e5",
        TextSecondary = "#a3aca6",
        LinesDefault = "#333b36",
        LinesInputs = "#333b36",
        Divider = "#333b36",
        Error = "#f2b8b5",
    };
}
