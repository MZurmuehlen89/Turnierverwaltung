using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Baut aus den Spielen einer Runde die Zeilen der Spiellisten (Spielplan und Spielauswahl der
/// Simulation).</summary>
internal static class SpielZeilenMapper
{
    /// <summary>Was für alle Zeilen eines Aufrufs gleich ist. Die Runde gehört nicht dazu: In der Mannschaftsansicht
    /// hat jedes Spiel seine eigene.</summary>
    private sealed record Zeilenkontext(
        IReadOnlyList<TurnierRunde> AlleRunden,
        IReadOnlyDictionary<int, int>? TeamGruppeMap = null,
        IReadOnlyDictionary<int, (string? Heim, string? Auswaerts)>? Vorschau = null,
        bool Mannschaftsansicht = false);

    /// <summary>Die Stelle eines Spiels in seiner Paarung.</summary>
    private readonly record struct Paarungsstelle(int Nummer, bool IstStart = false);

    /// <summary>Zeilen in der gelieferten Reihenfolge.</summary>
    public static List<SpielZeile> Zeilen(IReadOnlyList<Spiel> spiele, TurnierRunde? runde, IReadOnlyList<TurnierRunde> alleRunden)
    {
        var paarungsNummern = KoPaarungen.PaarungsNummern(spiele);
        var kontext = new Zeilenkontext(alleRunden);
        return spiele.Select(s => Zeile(s, runde, kontext, new Paarungsstelle(paarungsNummern[s.Id]))).ToList();
    }

    /// <summary>Zeilen des Spielplans: mit Gruppe und Platzhalter-Vorschau, K.-o.-Runden mit Hin-/Rückspiel
    /// nach Paarung statt nach Spielnummer — Hin- und Rückspiel stehen direkt untereinander, unter dem
    /// Rückspiel das Gesamtergebnis (Issue #340, Vorbild kicker.de-Paarungsansicht).</summary>
    public static List<SpielZeile> SpielplanZeilen(
        IReadOnlyList<Spiel> spiele, TurnierRunde? runde, IReadOnlyList<TurnierRunde> alleRunden,
        IReadOnlyDictionary<int, int> teamGruppeMap,
        IReadOnlyDictionary<int, (string? Heim, string? Auswaerts)> vorschau)
    {
        var paarungsNummern = KoPaarungen.PaarungsNummern(spiele);
        bool nachPaarung = runde is not null && runde.MitRueckspiel && runde.Rundenart.IstKoRunde();
        var reihenfolge = nachPaarung
            ? spiele.OrderBy(s => paarungsNummern[s.Id]).ThenBy(s => s.IstRueckspiel).ToList()
            : spiele;
        var hinspielErgebnisse = spiele
            .Where(s => !s.IstRueckspiel && s.Ergebnis is not null)
            .ToDictionary(s => s.Id, s => s.Ergebnis!);

        var kontext = new Zeilenkontext(alleRunden, teamGruppeMap, vorschau);
        var zeilen = new List<SpielZeile>(spiele.Count);
        int? letztePaarung = null;
        foreach (var s in reihenfolge)
        {
            int paarung = paarungsNummern[s.Id];
            bool paarungsStart = nachPaarung && letztePaarung is not null && paarung != letztePaarung;
            letztePaarung = paarung;

            var hinspielErgebnis = (nachPaarung || s.IstEntscheidungsspiel) && s.IstRueckspiel && s.HinspielId is int hinId
                ? hinspielErgebnisse.GetValueOrDefault(hinId)
                : null;
            zeilen.Add(Zeile(s, runde, kontext, new Paarungsstelle(paarung, paarungsStart), hinspielErgebnis));
        }
        return zeilen;
    }

    /// <summary>Zeilen der Mannschaftsansicht (#479): Spiele mehrerer Runden in der gelieferten Reihenfolge, jedes
    /// mit seiner Runde (<see cref="Spiel.TurnierRunde"/> muss geladen sein). K.-o.-Spiele tragen statt des
    /// Paarungs-Kürzels nur „Hinspiel“/„Rückspiel“ — die Paarungsnummer ergibt sich erst aus allen Spielen der
    /// Runde, und die Runde steht ohnehin daneben. Unter dem Rückspiel das Gesamtergebnis wie im Spielplan.</summary>
    public static List<SpielZeile> MannschaftsZeilen(IReadOnlyList<Spiel> spiele, IReadOnlyList<TurnierRunde> alleRunden)
    {
        var hinspielErgebnisse = spiele
            .Where(s => !s.IstRueckspiel && s.Ergebnis is not null)
            .ToDictionary(s => s.Id, s => s.Ergebnis!);

        var kontext = new Zeilenkontext(alleRunden, Mannschaftsansicht: true);
        return spiele.Select(s =>
        {
            bool istKo = s.TurnierRunde.Rundenart.IstKoRunde();
            var hinspielErgebnis = (istKo || s.IstEntscheidungsspiel) && s.IstRueckspiel && s.HinspielId is int hinId
                ? hinspielErgebnisse.GetValueOrDefault(hinId)
                : null;
            return Zeile(s, s.TurnierRunde, kontext, new Paarungsstelle(Nummer: 0), hinspielErgebnis);
        }).ToList();
    }

    private static SpielZeile Zeile(
        Spiel s, TurnierRunde? runde, Zeilenkontext kontext, Paarungsstelle stelle, SpielErgebnis? hinspielErgebnis = null)
    {
        (string? Heim, string? Auswaerts) vor = default;
        kontext.Vorschau?.TryGetValue(s.Id, out vor);
        var art = runde is null ? Gruppenbezeichnung.Buchstaben : Gruppenbezeichnungen.Bestimmen(runde, kontext.AlleRunden);
        string? Platzhalter(string? name) => runde is null ? name : PlatzhalterAnzeige.Text(name, runde, kontext.AlleRunden);
        string? heimVorschau = s.HeimMannschaftId is null ? vor.Heim : null;
        string? auswaertsVorschau = s.AuswaertsMannschaftId is null ? vor.Auswaerts : null;

        return new SpielZeile
        {
            Id = s.Id,
            Spielnummer = s.Spielnummer,
            Spieltag = s.Spieltag,
            KoLabel = EntscheidungsLabel(s)
                      ?? (kontext.Mannschaftsansicht ? HinRueckLabel(s, runde) : KoSpielLabel.Fuer(s, runde, stelle.Nummer)),
            EntscheidetPlatz = s.EntscheidetPlatz,
            NeutralerPlatz = s.NeutralerSpielort == true,
            HeimName = s.HeimMannschaft?.Name ?? (heimVorschau is not null ? $"({heimVorschau})" : null)
                       ?? Platzhalter(s.HeimPlatzhalterName) ?? "?",
            AuswaertsName = s.AuswaertsMannschaft?.Name ?? (auswaertsVorschau is not null ? $"({auswaertsVorschau})" : null)
                       ?? Platzhalter(s.AuswaertsPlatzhalterName) ?? "?",
            HeimWappen = MannschaftsIcon.Fuer(s.HeimMannschaft),
            AuswaertsWappen = MannschaftsIcon.Fuer(s.AuswaertsMannschaft),
            Status = s.Status,
            HatErgebnis = s.Ergebnis is not null,
            Stand = Spielstand.Von(s),
            ErgebnisText = s.Ergebnis is { } e ? $"{e.HeimToreGesamt}:{e.AuswaertsToreGesamt}" : "-:-",
            ErgebnisDetail = ErgebnisDetail(s.Ergebnis),
            GesamtText = GesamtText(hinspielErgebnis, s.Ergebnis),
            IstRueckspiel = s.IstRueckspiel,
            HinspielId = s.HinspielId,
            IstPlatzhalterSpiel = !s.HeimMannschaftId.HasValue || !s.AuswaertsMannschaftId.HasValue,
            HeimIstVorschau = heimVorschau is not null,
            AuswaertsIstVorschau = auswaertsVorschau is not null,
            GruppeNummer = GruppenNummer(s, kontext.TeamGruppeMap),
            Gruppenart = art,
            IstPaarungsStart = stelle.IstStart,
            RundeId = s.TurnierRundeId,
            HeimMannschaftId = s.HeimMannschaftId,
            AuswaertsMannschaftId = s.AuswaertsMannschaftId,
            RundeAnzeige = kontext.Mannschaftsansicht ? RundeAnzeige(runde, s.GruppenNummer, art) : ""
        };
    }

    /// <summary>K.-o.-Spiel der Mannschaftsansicht: „Hinspiel“/„Rückspiel“, Einzelspiel ohne Zusatz; Runden mit
    /// Spieltagen <c>null</c> (zeigen „ST n“).</summary>
    private static string? HinRueckLabel(Spiel s, TurnierRunde? runde) =>
        runde is null || !runde.Rundenart.IstKoRunde() ? null
        : !runde.MitRueckspiel ? ""
        : s.IstRueckspiel ? "Rückspiel" : "Hinspiel";

    // Issue #340: unter dem Rückspiel eine eigene Zeile mit dem Gesamtergebnis der Paarung.
    private static string GesamtText(SpielErgebnis? hinspiel, SpielErgebnis? rueckspiel) =>
        hinspiel is not null && rueckspiel is not null
            ? SpielErgebnisFormatierer.RueckspielGesamtText(hinspiel, rueckspiel)
            : "";

    /// <summary>„Entscheidungsspiel“, bei zwei Spielen mit Hin- oder Rückspiel (#484).</summary>
    internal static string EntscheidungsspielName(Spiel s) =>
        s.IstEntscheidungsHinspiel ? "Entscheidungsspiel (Hinspiel)"
        : s.IstRueckspiel ? "Entscheidungsspiel (Rückspiel)"
        : "Entscheidungsspiel";

    /// <summary>Spalte „ST“ eines Entscheidungsspiels (#484); <c>null</c> bei regulären Spielen.</summary>
    private static string? EntscheidungsLabel(Spiel s) =>
        !s.IstEntscheidungsspiel ? null
        : s.IstEntscheidungsHinspiel ? "Hinspiel"
        : s.IstRueckspiel ? "Rückspiel"
        : "Entsch.";

    private static string RundeAnzeige(TurnierRunde? runde, int? gruppenNummer, Gruppenbezeichnung art) =>
        (runde?.Name ?? "") + (gruppenNummer is int nr ? $" · Gr.{GruppenKennung.Kennung(nr, art)}" : "");

    /// <summary>Zusatz zum Ergebnis: wie es entschieden wurde (n.V., i.E.), sonst der Halbzeitstand.</summary>
    private static string ErgebnisDetail(SpielErgebnis? ergebnis)
    {
        if (ergebnis is not { } e) return "";

        string detail = SpielErgebnisFormatierer.DetailText(e);

        return detail.Length > 0
            ? detail
            : SpielErgebnisFormatierer.HalbzeitKlammer(
                e.EntscheidungArt, e.HeimToreRegulaer, e.AuswaertsToreRegulaer,
                e.HalbzeitHeimTore, e.HalbzeitAuswaertsTore);
    }

    // #397: gespeicherte Gruppe zuerst — die Team→Gruppe-Map ist nur noch Rückfall für Altdaten und kennt
    // Spiele mit Platzhalter-Heimteam nicht.
    private static int? GruppenNummer(Spiel s, IReadOnlyDictionary<int, int>? teamGruppeMap) =>
        s.GruppenNummer
        ?? (teamGruppeMap is not null && s.HeimMannschaftId is int heimId
            && teamGruppeMap.TryGetValue(heimId, out var gruppe)
                ? (int?)gruppe
                : null);
}
