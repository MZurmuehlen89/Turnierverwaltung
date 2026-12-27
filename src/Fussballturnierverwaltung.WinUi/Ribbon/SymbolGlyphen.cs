using Fussballturnierverwaltung.Praesentation.Ribbon;

namespace Fussballturnierverwaltung.WinUi.Ribbon;

/// <summary>Bildet ein <see cref="Symbol"/> auf eine Glyphe der Schrift Segoe Fluent Icons ab (#794). Codepunkte als
/// Escape statt als Zeichen: Die Glyphen liegen im privaten Unicode-Bereich und sind im Editor unsichtbar. Ohne
/// WinUI-Abhängigkeit, damit das Testprojekt die Datei verknüpfen und lückenlos prüfen kann.</summary>
public static class SymbolGlyphen
{
    /// <summary>Für Symbole ohne passende Glyphe der gezeichnete Pfad, sonst null. <see cref="Glyphe"/> kennt sie nicht.</summary>
    public static string? Pfad(Symbol symbol) => symbol == Symbol.Anonymisieren ? SymbolPfade.INCOGNITO : null;

    public static string Glyphe(Symbol symbol) => symbol switch
    {
        Symbol.Neu => "",              // Add
        Symbol.Speichern => "",        // Save
        Symbol.Abbrechen => "",        // Cancel
        Symbol.Loeschen => "",         // Delete
        Symbol.Rueckgaengig => "",     // Undo
        Symbol.Bestaetigen => "",      // CheckMark
        Symbol.Starten => "",          // Play
        Symbol.Erneuern => "",         // Refresh
        Symbol.Weiter => "",           // Next
        Symbol.Ueberspringen => "",    // FastForward
        Symbol.Mischen => "",          // Shuffle
        Symbol.Filtern => "",          // Filter
        Symbol.TvModus => "",          // TVMonitor
        Symbol.Ausfuehrlich => "",     // Zoom
        Symbol.Verlauf => "",          // History
        Symbol.Vorschau => "",         // RedEye
        Symbol.Kopieren => "",         // Copy
        Symbol.Pruefen => "",          // Sync
        Symbol.Sichern => "",          // SaveLocal
        Symbol.Wiederherstellen => "", // UpdateRestore
        Symbol.OrdnerOeffnen => "",    // FolderOpen
        Symbol.Bearbeiten => "\uE70F",       // Edit
        Symbol.Liste => "\uEA37",            // BulletedList
        Symbol.Statistik => "\uE9D2",        // AreaChart
        _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Symbol ohne Glyphe"),
    };
}
