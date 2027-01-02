namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Eintrag der Spieltag-Auswahl (Issue #363); <see cref="Nummer"/> <c>null</c> = "Alle Spieltage".</summary>
public sealed class SpieltagOption(int? nummer, string anzeige)
{
    /// <summary>Nummer des Eintrags „Entscheidungsspiel“ (#484) – kein Spieltag, deshalb hinter allen.</summary>
    public const int ENTSCHEIDUNGSSPIELE = int.MaxValue;

    public int? Nummer { get; } = nummer;
    public string Anzeige { get; } = anzeige;
}
