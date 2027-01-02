using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>#484: Spiele, Entscheidungsspiele und Rahmen für die Tests rund um das Entscheidungsspiel.</summary>
internal static class EntscheidungsspielTestdaten
{
    public static readonly PunkteRegel DreiPunkte =
        new() { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 };

    private static readonly Dictionary<int, Mannschaft> _teams = Enumerable.Range(1, 8)
        .ToDictionary(id => id, id => new Mannschaft { Id = id, Name = $"Team {id}" });

    public static Spiel Spiel(int heimId, int auswaertsId, int? heimTore = null, int? auswaertsTore = null, int? gruppe = null)
    {
        var spiel = new Spiel
        {
            HeimMannschaftId = heimId, HeimMannschaft = _teams[heimId],
            AuswaertsMannschaftId = auswaertsId, AuswaertsMannschaft = _teams[auswaertsId],
            GruppenNummer = gruppe,
            Status = SpielStatus.Geplant
        };
        if (heimTore is null || auswaertsTore is null) return spiel;

        spiel.Status = SpielStatus.Abgeschlossen;
        spiel.Ergebnis = new SpielErgebnis
        {
            HeimToreRegulaer = heimTore.Value,
            AuswaertsToreRegulaer = auswaertsTore.Value,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit,
            SiegerMannschaftId = heimTore > auswaertsTore ? heimId : auswaertsTore > heimTore ? auswaertsId : null
        };
        return spiel;
    }

    /// <summary>Einzel-Entscheidungsspiel um <paramref name="platz"/>, mit Toren auch gespielt.</summary>
#pragma warning disable S107 // Testdaten-Helfer: Aufrufer setzen nur einzelne der benannten optionalen Parameter
    public static Spiel Entscheidungsspiel(
        int platz, int heimId, int auswaertsId, int? heimTore = null, int? auswaertsTore = null, int? gruppe = null)
#pragma warning restore S107
    {
        var spiel = Spiel(heimId, auswaertsId, heimTore, auswaertsTore, gruppe);
        spiel.EntscheidetPlatz = platz;
        return spiel;
    }

    public static RankingRegel[] Regeln(params RankingRegelArt[] arten) =>
        [.. arten.Select(art => new RankingRegel
        {
            Regelart = art,
            Sortierrichtung = art == RankingRegelArt.Losentscheid ? Sortierrichtung.Aufsteigend : Sortierrichtung.Absteigend
        })];

    public static Entscheidungsspielregel Regel(EntscheidungsspielAnlass anlass, bool remis = false) =>
        new() { Anlass = anlass, RemisErlaubt = remis };

    public static TabellenZone Abstieg(int platz) =>
        new(null, platz, platz, null, "Abstieg", ZonenFarbe.Rot, BereichArt: TabellenBereichArt.Abstieg);

    /// <summary>Punkte, Tordifferenz, Tore, Entscheidungsspiel, Los.</summary>
    public static TabellenRegeln LigaRegeln(Entscheidungsspielrahmen? rahmen = null) => new(
        DreiPunkte,
        Regeln(RankingRegelArt.Punkte, RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore,
               RankingRegelArt.Entscheidungsspiel, RankingRegelArt.Losentscheid),
        Entscheidungsspiele: rahmen);

    /// <summary>Vier Teams, alles gespielt: 1 und 2 gleichauf vorn, 3 und 4 gleichauf hinten.</summary>
    public static Spiel[] ZweiGleichstaende() =>
        [Spiel(1, 2, 0, 0), Spiel(1, 3, 1, 0), Spiel(1, 4, 1, 0), Spiel(2, 3, 1, 0), Spiel(2, 4, 1, 0), Spiel(3, 4, 0, 0)];

    /// <summary>Drei Teams, die sich im Kreis 1:0 schlagen.</summary>
    public static Spiel[] Dreiergleichstand() => [Spiel(1, 2, 1, 0), Spiel(2, 3, 1, 0), Spiel(3, 1, 1, 0)];
}
