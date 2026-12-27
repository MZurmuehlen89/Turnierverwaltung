using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Validierung;

public class TurnierZugangValidator
{
    /// <param name="jetztUtc">Die Frist muss danach liegen; null = die Frist ist unverändert und wird nicht geprüft.</param>
    public ValidationErgebnis Validieren(TurnierZugangEingabe eingabe, DateTime? jetztUtc)
    {
        var fehler = new List<Feldfehler>();
        if (string.IsNullOrWhiteSpace(eingabe.Bezeichnung))
            fehler.Add(new("Bezeichnung darf nicht leer sein.", nameof(TurnierZugangEingabe.Bezeichnung)));
        else if (eingabe.Bezeichnung.Trim().Length > TurnierZugang.MAX_BEZEICHNUNG)
            fehler.Add(new($"Bezeichnung darf maximal {TurnierZugang.MAX_BEZEICHNUNG} Zeichen haben.",
                nameof(TurnierZugangEingabe.Bezeichnung)));
        if (eingabe.GueltigBis <= jetztUtc)
            fehler.Add(new("Die Frist muss in der Zukunft liegen.", nameof(TurnierZugangEingabe.GueltigBis)));
        return ValidationErgebnis.Aus(fehler);
    }
}
