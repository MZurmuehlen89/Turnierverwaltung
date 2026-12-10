using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Prüft die Runden und Übergangsregeln des Runden-Tabs (#725 C): beide Validatoren und das K.-o.-Regelwerk (#624)
/// in einem Ablauf. Die Regelzeilen, die an den Validator und an <see cref="RundenMeldungen"/> gehen, stammen aus
/// demselben Aufruf – ihre Reihenfolge bestimmt, zu welcher Regel ein Klick auf die Meldung springt (#601).
/// Hält keinen Zustand über die Rundenliste (sie wird bei jedem Laden ausgetauscht).</summary>
public sealed class RundenPruefung(TurnierValidator turnierValidator, UebergangsregelValidator uebergangsregelValidator)
{
    public RundenMeldungen Pruefen(
        ObservableCollection<RundeZeile> runden, List<TurnierRundeEingabe> eingaben,
        RundenUebergaenge uebergaenge, Regelwerk? standardRegelwerk)
    {
        if (runden.Count == 0) return RundenMeldungen.Keine;
        var regelZeilen = uebergaenge.VollstaendigeRegelZeilen();
        return RundenMeldungen.Verteilen(runden,
            turnierValidator.RundenValidieren(eingaben).Meldungen.Concat(KoRegelwerkFehler(runden, standardRegelwerk)).ToList(),
            uebergaenge.Bloecke, regelZeilen,
            uebergangsregelValidator.Validieren(runden.Select(RundenZeilenAbbildung.ZuBerechnung).ToList(),
                RundenUebergaenge.RegelEingaben(runden, regelZeilen)).Meldungen);
    }

    /// <summary>#624: K.-o.-Runden brauchen ein wirksames Regelwerk (eigenes oder Turnierstandard) mit Entscheidungsverfahren.</summary>
    private static IEnumerable<Feldfehler> KoRegelwerkFehler(ObservableCollection<RundeZeile> runden, Regelwerk? standardRegelwerk) => runden
        .Select((z, index) => (Text: KoRegelwerk.Fehler(z.Name, z.Rundenart, z.Regelwerk.Wert, standardRegelwerk), index))
        .Where(x => x.Text is not null)
        .Select(x => new Feldfehler(x.Text!, nameof(RundeZeile.Regelwerk), x.index));
}
