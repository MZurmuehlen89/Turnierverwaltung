namespace Fussballturnierverwaltung.Application.Turniere.Eingaben;

/// <summary>Die geprüften Quoten-Eingaben eines Speichervorgangs: zwischen Prüfen und Ersetzen liegt das
/// Speichern der Basisdaten, ersetzt wird genau das, was geprüft wurde.</summary>
public record TurnierQuotenEingaben(
    IReadOnlyList<VerbandsQuoteZeileEingabe> VerbandsQuoten,
    IReadOnlyList<LandesQuoteZeileEingabe> LandesQuoten,
    int? EingangsKapazitaet);
