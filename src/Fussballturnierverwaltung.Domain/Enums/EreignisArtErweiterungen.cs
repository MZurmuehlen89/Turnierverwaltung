namespace Fussballturnierverwaltung.Domain.Enums;

/// <summary>Zentrale Abfragen auf <see cref="EreignisArt"/> (#831).</summary>
public static class EreignisArtErweiterungen
{
    /// <summary>Die Karten, die die Fairplay-Wertung zählt – nur sie lädt die Tabellenberechnung. EF-Queries brauchen
    /// die Liste (eine Erweiterungsmethode ist nicht übersetzbar).</summary>
    public static IReadOnlyList<EreignisArt> Kartenarten { get; } = [EreignisArt.GelbeKarte, EreignisArt.RoteKarte];
}
