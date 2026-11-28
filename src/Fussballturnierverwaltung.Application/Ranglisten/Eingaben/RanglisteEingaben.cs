using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Ranglisten.Eingaben;

public record RanglistenEintragEingabe(int MannschaftId, int Rang, int? Punkte);

/// <summary>Eintrag einer Länder-Rangliste (#729); Punkte mit bis zu drei Nachkommastellen.</summary>
public record LandRanglistenEintragEingabe(int LandId, int Rang, decimal? Punkte);

/// <summary>Abschnitt der Ligapyramide (#393, #477); <paramref name="Id"/> null = neu angelegt.</summary>
public record RanglistenAbschnittEingabe(int? Id, string Name, int Spielklasse, int BisPlatz);

/// <param name="LandEintraege">Nur bei <paramref name="Art"/> = Länder; null = keine (#729).</param>
public record RanglisteErstellenEingabe(
    string Name,
    DateOnly Datum,
    string Quelle,
    IReadOnlyList<RanglistenEintragEingabe> Eintraege,
    int? ProfigrenzeSpielklasse = null,
    IReadOnlyList<RanglistenAbschnittEingabe>? Abschnitte = null,
    int? PokalsiegerId = null,
    RanglistenArt Art = RanglistenArt.Mannschaften,
    IReadOnlyList<LandRanglistenEintragEingabe>? LandEintraege = null);

/// <param name="Abschnitte">null = keine Abschnitte, wie beim Erstellen (#477, #596).</param>
/// <param name="PokalsiegerId">Wie die Profigrenze immer mitzugeben (#583).</param>
/// <param name="LandEintraege">Es gilt die gespeicherte Art der Rangliste (#729).</param>
public record RanglisteAktualisierenEingabe(
    string Name,
    DateOnly Datum,
    string Quelle,
    IReadOnlyList<RanglistenEintragEingabe> Eintraege,
    int? ProfigrenzeSpielklasse = null,
    IReadOnlyList<RanglistenAbschnittEingabe>? Abschnitte = null,
    int? PokalsiegerId = null,
    IReadOnlyList<LandRanglistenEintragEingabe>? LandEintraege = null);
