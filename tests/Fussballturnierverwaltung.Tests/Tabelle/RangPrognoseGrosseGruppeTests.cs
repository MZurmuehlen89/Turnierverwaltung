using System.Diagnostics;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>Issue #863: Die Rangprognose der Gruppe bleibt auch bei großen Gruppen schnell und meldet dabei nie einen
/// zu engen Bereich. Maßstab ist die vollständige Rechnung über alle Ergebniskombinationen.</summary>
public class RangPrognoseGrosseGruppeTests
{
    private static readonly PunkteRegel _dreiPunkte =
        new() { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 };

    private static readonly TabellenRegeln _ohneRegelset = new(_dreiPunkte, []);

    private static readonly Dictionary<int, Mannschaft> _teams = Enumerable.Range(1, 8)
        .ToDictionary(id => id, id => new Mannschaft { Id = id, Name = $"Team {id}" });

    // ── Aufbau ────────────────────────────────────────────────────────────

    private static Spiel Offen(int nummer, int heimId, int auswaertsId) => new()
    {
        Spielnummer = nummer,
        HeimMannschaftId = heimId, HeimMannschaft = _teams[heimId],
        AuswaertsMannschaftId = auswaertsId, AuswaertsMannschaft = _teams[auswaertsId],
        Status = SpielStatus.Geplant
    };

    private static Spiel MitErgebnis(Spiel spiel, int heimTore, int auswaertsTore) => new()
    {
        Spielnummer = spiel.Spielnummer,
        HeimMannschaftId = spiel.HeimMannschaftId, HeimMannschaft = spiel.HeimMannschaft,
        AuswaertsMannschaftId = spiel.AuswaertsMannschaftId, AuswaertsMannschaft = spiel.AuswaertsMannschaft,
        Status = SpielStatus.Abgeschlossen,
        Ergebnis = new SpielErgebnis
        {
            HeimToreRegulaer = heimTore, AuswaertsToreRegulaer = auswaertsTore,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit
        }
    };

    /// <summary>Jeder gegen jeden nach Spieltagen (Kreisverfahren), auf Wunsch mit Rückspiel.</summary>
    private static List<Spiel> Spielplan(int teams, bool mitRueckspiel)
    {
        int plaetze = teams + teams % 2;
        var hinrunde = Enumerable.Range(0, plaetze - 1)
            .SelectMany(tag => Enumerable.Range(0, plaetze / 2).Select(i => Paarung(plaetze, tag, i)))
            .Where(p => p.Heim <= teams && p.Gast <= teams)
            .ToList();
        var paarungen = mitRueckspiel ? [.. hinrunde, .. hinrunde.Select(p => (Heim: p.Gast, Gast: p.Heim))] : hinrunde;
        return [.. paarungen.Select((p, i) => Offen(i + 1, p.Heim, p.Gast))];
    }

    private static (int Heim, int Gast) Paarung(int plaetze, int tag, int i)
    {
        int heim = i == 0 ? plaetze : (tag + i) % (plaetze - 1) + 1;
        int gast = (tag + plaetze - 1 - i) % (plaetze - 1) + 1;
        return (heim, gast);
    }

    /// <summary>Alle Spiele bis auf die letzten <paramref name="offen"/> gespielt; das Team mit der kleineren Id gewinnt 1:0.</summary>
    private static List<Spiel> FavoritGewinnt(int teams, bool mitRueckspiel, int offen)
    {
        var plan = Spielplan(teams, mitRueckspiel);
        return [.. plan.Select((s, i) => i >= plan.Count - offen ? s : FavoritSiegt(s))];
    }

    private static Spiel FavoritSiegt(Spiel spiel) =>
        spiel.HeimMannschaftId < spiel.AuswaertsMannschaftId ? MitErgebnis(spiel, 1, 0) : MitErgebnis(spiel, 0, 1);

    private static GruppenTabelle Gruppe(IReadOnlyList<Spiel> spiele, TabellenRegeln regeln) =>
        GruppenRechner.GruppenTabelleBerechnen(1, spiele, bisSpieltag: null, regeln);

    // ── Dauer ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task GruppenRaengeSetzen_AchtTeamsAchtOffeneSpiele_UnterEinerSekunde()
    {
        var spiele = FavoritGewinnt(teams: 8, mitRueckspiel: false, offen: 8);
        var gruppe = Gruppe(spiele, _ohneRegelset);

        var uhr = Stopwatch.StartNew();
        var rechnung = Task.Run(() => RangPrognose.GruppenRaengeSetzen(gruppe, spiele, _ohneRegelset), TestContext.Current.CancellationToken);
        await Task.WhenAny(rechnung, Task.Delay(TimeSpan.FromSeconds(12), TestContext.Current.CancellationToken));

        rechnung.IsCompletedSuccessfully.Should().BeTrue("die Rechnung war nach 12 s noch nicht fertig");
        uhr.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
        gruppe.Tabelle.Should().OnlyContain(e => e.BesterRang <= e.Rang && e.SchlechtesterRang >= e.Rang);
    }

    // ── Vergleich mit der vollständigen Rechnung ──────────────────────────

    private static readonly (int Heim, int Gast)[] _ausgaenge = [(1, 0), (1000, 0), (0, 1), (0, 1000), (0, 0), (500, 500)];

    private static RankingRegel Regel(RankingRegelArt art) => new() { Regelart = art, Sortierrichtung = Sortierrichtung.Absteigend };

    private static TabellenRegeln Regelset(string name) => name switch
    {
        "ohne"              => _ohneRegelset,
        "DirekterVergleich" => new(_dreiPunkte, [Regel(RankingRegelArt.Punkte), Regel(RankingRegelArt.DirekterVergleichPunkte), Regel(RankingRegelArt.Tordifferenz)]),
        "ToreVorPunkten"    => new(_dreiPunkte, [Regel(RankingRegelArt.ErzielteTore), Regel(RankingRegelArt.Punkte)]),
        _                   => throw new ArgumentOutOfRangeException(nameof(name))
    };

    /// <summary>Bester und schlechtester Rang ohne Abkürzung, unabhängig von <see cref="RangPrognose"/>: eigene offene
    /// Spiele hoch gewonnen bzw. verloren, für die fremden jede Kombination der sechs Ausgänge.</summary>
    private static (int Bester, int Schlechtester) VollstaendigRechnen(List<Spiel> spiele, int teamId, TabellenRegeln regeln)
    {
        return (Raenge(gewinnt: true).Min(), Raenge(gewinnt: false).Max());

        IEnumerable<int> Raenge(bool gewinnt) => Kombinationen(spiele, teamId, gewinnt)
            .Select(k => TabellenRechner.TabelleBerechnen(k, regeln).Single(e => e.Mannschaft.Id == teamId).Rang);
    }

    private static IEnumerable<List<Spiel>> Kombinationen(List<Spiel> spiele, int teamId, bool gewinnt)
    {
        IEnumerable<List<Spiel>> bisher = [[]];
        foreach (var spiel in spiele)
        {
            List<Spiel> varianten = Varianten(spiel, teamId, gewinnt);
            bisher = bisher.SelectMany(k => varianten.Select(v => new List<Spiel>([.. k, v])));
        }
        return bisher;
    }

    private static List<Spiel> Varianten(Spiel spiel, int teamId, bool gewinnt)
    {
        if (spiel.Ergebnis is not null) return [spiel];
        if (spiel.HeimMannschaftId == teamId) return [gewinnt ? MitErgebnis(spiel, 1000, 0) : MitErgebnis(spiel, 0, 1000)];
        if (spiel.AuswaertsMannschaftId == teamId) return [gewinnt ? MitErgebnis(spiel, 0, 1000) : MitErgebnis(spiel, 1000, 0)];
        return [.. _ausgaenge.Select(a => MitErgebnis(spiel, a.Heim, a.Gast))];
    }

    /// <summary>Spielstände mit 1 bis 5 offenen Spielen und zufälligen, in jedem Lauf gleichen Ergebnissen davor.</summary>
    private static IEnumerable<List<Spiel>> Spielstaende(int teams, bool mitRueckspiel) =>
        from offen in Enumerable.Range(1, 5)
        from seed in Enumerable.Range(0, 4)
        select ZufaelligGespielt(Spielplan(teams, mitRueckspiel), offen, new Random(seed * 100 + offen));

    private static List<Spiel> ZufaelligGespielt(List<Spiel> plan, int offen, Random zufall) =>
        [.. plan.Select((s, i) => i >= plan.Count - offen ? s : MitErgebnis(s, zufall.Next(4), zufall.Next(4)))];

    [Theory]
    [InlineData(false, "ohne")]
    [InlineData(true, "ohne")]
    [InlineData(false, "DirekterVergleich")]
    [InlineData(true, "DirekterVergleich")]
    [InlineData(false, "ToreVorPunkten")]
    public void GruppenRaengeSetzen_VierTeams_WieDieVollstaendigeRechnung(bool mitRueckspiel, string regelset)
    {
        var regeln = Regelset(regelset);
        foreach (var spiele in Spielstaende(4, mitRueckspiel))
        {
            var gruppe = Gruppe(spiele, regeln);

            RangPrognose.GruppenRaengeSetzen(gruppe, spiele, regeln);

            foreach (var eintrag in gruppe.Tabelle)
            {
                var erwartet = VollstaendigRechnen(spiele, eintrag.Mannschaft.Id, regeln);
                (eintrag.BesterRang, eintrag.SchlechtesterRang).Should().Be(erwartet);
                eintrag.SicherPositioniert.Should().Be(erwartet.Bester == erwartet.Schlechtester && erwartet.Bester == eintrag.Rang);
            }
        }
    }

    [Theory]
    [InlineData("ohne")]
    [InlineData("DirekterVergleich")]
    [InlineData("ToreVorPunkten")]
    public void GruppenRaengeSetzen_NurSchranken_UmschliessenDieVollstaendigeRechnung(string regelset)
    {
        var regeln = Regelset(regelset);
        foreach (var spiele in Spielstaende(4, mitRueckspiel: true))
        {
            var gruppe = Gruppe(spiele, regeln);

            RangPrognose.GruppenRaengeSetzen(gruppe, spiele, regeln, hoechstensKombinationen: 0);

            foreach (var eintrag in gruppe.Tabelle)
            {
                var (bester, schlechtester) = VollstaendigRechnen(spiele, eintrag.Mannschaft.Id, regeln);
                eintrag.BesterRang.Should().BeLessThanOrEqualTo(bester);
                eintrag.SchlechtesterRang.Should().BeGreaterThanOrEqualTo(schlechtester);
                if (eintrag.SicherPositioniert) (bester, schlechtester).Should().Be((eintrag.Rang, eintrag.Rang));
            }
        }
    }

    // ── Schranken im Einzelnen ────────────────────────────────────────────

    /// <summary>Team 1 ist mit 9 Punkten fertig, 2 hat 3, 3 und 4 haben keinen; offen sind 2–4 und 3–4.</summary>
    private static List<Spiel> TeamEinsUneinholbar() =>
    [
        MitErgebnis(Offen(1, 1, 2), 1, 0), MitErgebnis(Offen(2, 1, 3), 1, 0), MitErgebnis(Offen(3, 1, 4), 1, 0),
        MitErgebnis(Offen(4, 2, 3), 1, 0), Offen(5, 2, 4), Offen(6, 3, 4)
    ];

    private static List<(int Id, int? Bester, int? Schlechtester)> NurSchranken(List<Spiel> spiele, TabellenRegeln regeln)
    {
        var gruppe = Gruppe(spiele, regeln);
        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, regeln, hoechstensKombinationen: 0);
        return [.. gruppe.Tabelle.OrderBy(e => e.Mannschaft.Id).Select(e => (e.Mannschaft.Id, e.BesterRang, e.SchlechtesterRang))];
    }

    [Fact]
    public void GruppenRaengeSetzen_NurSchranken_RechnenMitDenPunkten()
    {
        // Verliert 2 gegen 4, hat 4 drei Punkte und 3 kann sie noch erreichen: beide mindestens gleichauf → Platz 4.
        NurSchranken(TeamEinsUneinholbar(), _ohneRegelset).Should().Equal((1, 1, 1), (2, 2, 4), (3, 2, 4), (4, 2, 4));
    }

    [Fact]
    public void GruppenRaengeSetzen_NurSchrankenOhnePunkteAlsErstesKriterium_LassenAllesOffen()
    {
        // Entscheiden die Tore vor den Punkten, sagt der Punktevorsprung von Team 1 nichts über seinen Rang.
        NurSchranken(TeamEinsUneinholbar(), Regelset("ToreVorPunkten")).Should().Equal((1, 1, 4), (2, 1, 4), (3, 1, 4), (4, 1, 4));
    }

    [Fact]
    public void GruppenRaengeSetzen_TeamNurGegenUnbenanntenOffenenPlatz_GiltNichtAlsSicher()
    {
        // Ohne Platzhaltername gilt die Gruppe nicht als unvollständig (GruppenRechner.OffenePlaetze), Team 3 kommt aber
        // in keinem Spiel mit zwei bekannten Teams vor und fehlt in jeder durchgerechneten Tabelle.
        var gegenUnbekannt = Offen(3, 3, 4);
        gegenUnbekannt.AuswaertsMannschaftId = null;
        gegenUnbekannt.AuswaertsMannschaft = null;
        List<Spiel> spiele = [Offen(1, 1, 2), Offen(2, 2, 1), gegenUnbekannt];
        var gruppe = Gruppe(spiele, _ohneRegelset);

        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, _ohneRegelset);

        gruppe.Tabelle.Single(e => e.Mannschaft.Id == 3).SicherPositioniert.Should().BeFalse();
    }

    [Theory]
    [InlineData(6, 2)]
    [InlineData(5, 3)]
    public void GruppenRaengeSetzen_GenauAnDerGrenze_RechnetNochVollstaendig(int hoechstensKombinationen, int schlechtesterRang)
    {
        // Team 1 ist mit 3 Punkten fertig, 2–3 ist offen (6 Kombinationen). Nur einer von beiden kann 3 Punkte erreichen;
        // die Schranke betrachtet jeden für sich und zählt beide.
        List<Spiel> spiele = [MitErgebnis(Offen(1, 1, 2), 1, 0), Offen(2, 2, 3)];
        var gruppe = Gruppe(spiele, _ohneRegelset);

        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, _ohneRegelset, hoechstensKombinationen);

        gruppe.Tabelle.Single(e => e.Mannschaft.Id == 1).SchlechtesterRang.Should().Be(schlechtesterRang);
    }

    [Fact]
    public void GruppenRaengeSetzen_NurSchrankenMitPunktenFuerNiederlage_ZaehlenDieMindestpunkteDerRivalen()
    {
        // Regel 3/2/1: alle vier haben nach einem Remis 2 Punkte, 1 und 4 sind fertig. 2 und 3 bekommen im Rückspiel
        // mindestens einen Punkt dazu und liegen damit sicher vor Team 1.
        var regeln = new TabellenRegeln(new PunkteRegel { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 2, PunkteFuerNiederlage = 1 }, []);
        List<Spiel> spiele = [MitErgebnis(Offen(1, 1, 4), 0, 0), MitErgebnis(Offen(2, 2, 3), 0, 0), Offen(3, 3, 2)];

        NurSchranken(spiele, regeln)[0].Should().Be((1, 3, 4));
    }

    [Fact]
    public void GruppenRaengeSetzen_NurSchrankenMitPunktevortrag_RechnenMitDenPunkten()
    {
        // #355: Mit Punktevortrag entscheiden die Punkte vor allen Kriterien des Regelsets, ohne Einträge nicht.
        var mitVortrag = Regelset("ToreVorPunkten") with { Vortraege = new Dictionary<int, Vortragswert> { [1] = Vortragswert.Keiner } };
        var leer       = Regelset("ToreVorPunkten") with { Vortraege = new Dictionary<int, Vortragswert>() };

        NurSchranken(TeamEinsUneinholbar(), mitVortrag)[0].Should().Be((1, 1, 1));
        NurSchranken(TeamEinsUneinholbar(), leer)[0].Should().Be((1, 1, 4));
    }
}
