using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Infrastructure.Seed.Daten;

/// <summary>Reglemente einzelner Wettbewerbe (#484): je Eintrag ein RankingRegelSet und ein gleichnamiges Regelwerk.
/// Alle Rangfolgen beginnen mit den Punkten und enden mit dem Los, weil das Programm eindeutige Plätze braucht
/// (Plätze ohne Bedeutung werden real teils geteilt). „Annahme“ markiert, was nicht im Reglement belegt ist.</summary>
public static class ReglementSeedDaten
{
    public const string BUNDESLIGA = "Bundesliga (DFL)";
    public const string PREMIER_LEAGUE = "Premier League (England)";
    public const string SERIE_A = "Serie A (Italien)";
    public const string LA_LIGA = "La Liga (Spanien)";
    public const string LIGUE_1 = "Ligue 1 (Frankreich)";
    public const string OESTERREICH = "Österreichische Bundesliga (ÖFB)";
    public const string BELGIEN_GRUNDDURCHGANG = "Belgische Pro League (Grunddurchgang)";
    public const string WM_1958_GRUPPENPHASE = "FIFA WM 1958 (Gruppenphase)";

    private sealed record Reglement(
        string Name, string Rangfolge, RankingRegelArt[] Kriterien, Entscheidungsspielregel[] Entscheidungsspiele,
        VerfahrenArt[] Verfahren, int PunkteFuerSieg = 3);

    private static readonly VerfahrenArt[] _verlaengerungUndElfmeter =
        [VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen];

    // Neu erzeugt je Aufruf: die Zeilen werden als Entitäten ihres Sets gespeichert.
    private static Reglement[] Reglemente() =>
    [
        // DFL-Spielordnung, Stand 04.12.2026: Gesamtergebnis und Auswärtstore des direkten Vergleichs, Auswärtstore
        // aller Spiele, dann Entscheidungsspiel auf neutralem Platz — ohne Einschränkung auf Plätze.
        // Annahme: Verlängerung und Elfmeterschießen.
        new(BUNDESLIGA, "Tordifferenz, Tore, direkter Vergleich (Gesamtergebnis, Auswärtstore), Auswärtstore, Entscheidungsspiel",
        [
            RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore, RankingRegelArt.DirekterVergleichTordifferenz,
            RankingRegelArt.DirekterVergleichAuswaertstore, RankingRegelArt.AuswaertsToreGesamt,
            RankingRegelArt.Entscheidungsspiel,
        ], AlleZonenNeutral(), _verlaengerungUndElfmeter),

        // Handbuch 2023/24, Regel C.17. Annahme: Verlängerung und Elfmeterschießen (das Format legt der Vorstand fest).
        new(PREMIER_LEAGUE, "Tordifferenz, Tore, direkter Vergleich (Punkte, Auswärtstore), Entscheidungsspiel",
        [
            RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore, RankingRegelArt.DirekterVergleichPunkte,
            RankingRegelArt.DirekterVergleichAuswaertstore, RankingRegelArt.Entscheidungsspiel,
        ], AlleZonenNeutral(), _verlaengerungUndElfmeter),

        // Seit 2022/23 (Presse 2023 und 2025): um die Meisterschaft ein Spiel beim besser Platzierten, um den Abstieg
        // Hin- und Rückspiel mit dem Rückspiel dort, ohne Auswärtstorregel; jeweils ohne Verlängerung.
        new(SERIE_A, "Entscheidungsspiel um Meisterschaft und Abstieg, dann direkter Vergleich, Tordifferenz, Tore",
        [
            RankingRegelArt.Entscheidungsspiel, RankingRegelArt.DirekterVergleichPunkte,
            RankingRegelArt.DirekterVergleichTordifferenz, RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore,
        ],
        [
            Regel(EntscheidungsspielAnlass.Titel, EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.BesserPlatzierter),
            Regel(EntscheidungsspielAnlass.Abstieg, EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter),
        ], [VerfahrenArt.Elfmeterschiessen]),

        // RFEF-Reglement Art. 201 (Fassung 2018/19). Annahme: betroffene Plätze, Verlängerung und Elfmeterschießen.
        new(LA_LIGA, "direkter Vergleich, Tordifferenz, Tore, Fairplay, Entscheidungsspiel",
        [
            RankingRegelArt.DirekterVergleichPunkte, RankingRegelArt.DirekterVergleichTordifferenz,
            RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore, RankingRegelArt.FairplayWertung,
            RankingRegelArt.Entscheidungsspiel,
        ], AlleZonenNeutral(), _verlaengerungUndElfmeter),

        // LFP-Reglement 2025/26: kein Entscheidungsspiel.
        new(LIGUE_1, "Tordifferenz, direkter Vergleich, Tore, Siege, Auswärtssiege, Fairplay",
        [
            RankingRegelArt.Tordifferenz, RankingRegelArt.DirekterVergleichPunkte,
            RankingRegelArt.DirekterVergleichTordifferenz, RankingRegelArt.ErzielteTore, RankingRegelArt.Siege,
            RankingRegelArt.AuswaertsSiege, RankingRegelArt.FairplayWertung,
        ], [], []),

        // ÖFB-Meisterschaftsregeln § 9 (Fassung ab 01.07.2021): kein Entscheidungsspiel.
        new(OESTERREICH, "direkter Vergleich, Tordifferenz, Tore, Siege, Auswärtssiege, Auswärtstore",
        [
            RankingRegelArt.DirekterVergleichPunkte, RankingRegelArt.DirekterVergleichTordifferenz,
            RankingRegelArt.DirekterVergleichErzielteTore, RankingRegelArt.DirekterVergleichAuswaertstore,
            RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore, RankingRegelArt.Siege,
            RankingRegelArt.AuswaertsSiege, RankingRegelArt.AuswaertsToreGesamt,
        ], [], []),

        // Testspiel als letztes Kriterium (Presse 2026). Annahme: Reihenfolge der Auswärtskriterien, Ort und Format.
        new(BELGIEN_GRUNDDURCHGANG, "Siege, Tordifferenz, Tore, Auswärtstore, Auswärtssiege, Entscheidungsspiel",
        [
            RankingRegelArt.Siege, RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore,
            RankingRegelArt.AuswaertsToreGesamt, RankingRegelArt.AuswaertsSiege, RankingRegelArt.Entscheidungsspiel,
        ], AlleZonenNeutral(), _verlaengerungUndElfmeter),

        // WM 1958 (nur Suchergebnisse): um Platz 2/3 ein Spiel mit Verlängerung; endet es remis, entscheidet der
        // Torquotient. Nur die Qualifikation ist geregelt, um den Gruppensieg wurde nicht gespielt.
        new(WM_1958_GRUPPENPHASE, "Entscheidungsspiel um den Einzug ins Viertelfinale, dann Torquotient",
        [
            RankingRegelArt.Entscheidungsspiel, RankingRegelArt.Torquotient,
        ],
        [
            Regel(EntscheidungsspielAnlass.Qualifikation, EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.Neutral, remisErlaubt: true),
        ], [VerfahrenArt.VerlaengerungKlassisch], PunkteFuerSieg: 2),
    ];

    public static IEnumerable<RankingRegelSet> Sets() =>
        Reglemente().Select(r => new RankingRegelSet
        {
            Name = r.Name,
            Beschreibung = $"Punkte, {r.Rangfolge}, Los",
            Entscheidungsspielregeln = [.. r.Entscheidungsspiele],
        });

    public static IEnumerable<(string SetName, int Reihenfolge, RankingRegelArt Regelart)> Eintraege() =>
        Reglemente().SelectMany(r =>
            new[] { RankingRegelArt.Punkte }.Concat(r.Kriterien).Append(RankingRegelArt.Losentscheid)
                .Select((art, index) => (r.Name, index + 1, art)));

    public static IEnumerable<(Regelwerk Regelwerk, int Sieg, int Unentschieden, int Niederlage, VerfahrenArt[] Verfahren)>
        Regelwerke(IReadOnlyDictionary<string, int> rankingRegelSetLookup) =>
        Reglemente().Select(r => (
            new Regelwerk
            {
                Name = r.Name,
                Beschreibung = $"{r.PunkteFuerSieg} Punkte für Sieg; bei Punktgleichheit {r.Rangfolge}.",
                RankingRegelSetId = rankingRegelSetLookup.GetValueOrDefault(r.Name),
            },
            r.PunkteFuerSieg, 1, 0, r.Verfahren));

    private static Entscheidungsspielregel[] AlleZonenNeutral() =>
    [
        .. new[] { EntscheidungsspielAnlass.Titel, EntscheidungsspielAnlass.Qualifikation, EntscheidungsspielAnlass.Abstieg }
            .Select(anlass => Regel(anlass, EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.Neutral))
    ];

    private static Entscheidungsspielregel Regel(
        EntscheidungsspielAnlass anlass, EntscheidungsspielFormat format, EntscheidungsspielOrt ort, bool remisErlaubt = false) =>
        new() { Anlass = anlass, Format = format, Spielort = ort, RemisErlaubt = remisErlaubt };
}
