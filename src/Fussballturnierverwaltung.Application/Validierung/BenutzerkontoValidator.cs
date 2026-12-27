using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Validierung;

public class BenutzerkontoValidator
{
    /// <param name="jetztUtc">Eine Frist muss danach liegen; null = die Frist ist unverändert und wird nicht geprüft.</param>
    public ValidationErgebnis Validieren(BenutzerkontoEingabe eingabe, DateTime? jetztUtc)
    {
        var fehler = new List<Feldfehler>();
        if (string.IsNullOrWhiteSpace(eingabe.Name))
            fehler.Add(new("Name darf nicht leer sein.", nameof(BenutzerkontoEingabe.Name)));
        else if (eingabe.Name.Trim().Length > Benutzerkonto.MAX_NAME)
            fehler.Add(new($"Name darf maximal {Benutzerkonto.MAX_NAME} Zeichen haben.", nameof(BenutzerkontoEingabe.Name)));
        if (eingabe.GueltigBis <= jetztUtc)
            fehler.Add(new("Die Frist muss in der Zukunft liegen.", nameof(BenutzerkontoEingabe.GueltigBis)));
        return ValidationErgebnis.Aus(fehler);
    }
}
