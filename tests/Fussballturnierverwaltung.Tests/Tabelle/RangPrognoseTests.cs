using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>Issue #439: Rang-Schranken der Liga und mögliche Ränge der Gruppe direkt gegen die Prognose,
/// ohne Datenbank. Die Sonderfälle der Ergebniskombinationen (#201/#202/#205/#206/#427) bleiben in
/// <see cref="TabellenServiceTests"/>.</summary>
public class RangPrognoseTests
{
    private static readonly PunkteRegel _dreiPunkte =
        new() { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 };

    private static readonly Dictionary<int, Mannschaft> _teams = Enumerable.Range(1, 4)
        .ToDictionary(id => id, id => new Mannschaft { Id = id, Name = $"Team {id}" });

    private static readonly TurnierRunde _liga = new() { Rundenart = Rundenart.Liga };

    private static int _naechsteSpielnummer;

    private static Spiel Spiel(int heimId, int auswaertsId, int? heimTore = null, int? auswaertsTore = null, int? spieltag = null)
    {
        var spiel = new Spiel
        {
            Spielnummer = Interlocked.Increment(ref _naechsteSpielnummer),
            HeimMannschaftId = heimId, HeimMannschaft = _teams[heimId],
            AuswaertsMannschaftId = auswaertsId, AuswaertsMannschaft = _teams[auswaertsId],
            Spieltag = spieltag,
            Status = SpielStatus.Geplant
        };
        if (heimTore is null || auswaertsTore is null) return spiel;

        spiel.Status = SpielStatus.Abgeschlossen;
        spiel.Ergebnis = new SpielErgebnis
        {
            HeimToreRegulaer = heimTore.Value,
            AuswaertsToreRegulaer = auswaertsTore.Value,
            EntscheidungArt = EntscheidungArt.RegulaereSpielzeit
        };
        return spiel;
    }

    private static IReadOnlyList<TabellenEintrag> LigaMitRaengen(TurnierRunde runde, params Spiel[] spiele)
    {
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, []));
        RangPrognose.LigaRaengeSetzen(tabelle, runde, spiele, _dreiPunkte);
        return tabelle;
    }

    private static GruppenTabelle GruppeMitRaengen(params Spiel[] spiele)
    {
        var gruppe = new GruppenTabelle(1, TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, [])));
        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, new(_dreiPunkte, []));
        return gruppe;
    }

    private static TabellenEintrag Team(IReadOnlyList<TabellenEintrag> tabelle, int id) =>
        tabelle.Single(e => e.Mannschaft.Id == id);

    // ── Liga ──────────────────────────────────────────────────────────────

    [Fact]
    public void LigaRaengeSetzen_AllesGespielt_JederRangIstFinal()
    {
        var tabelle = LigaMitRaengen(_liga, Spiel(1, 2, 2, 0), Spiel(2, 3, 1, 0), Spiel(3, 1, 0, 1));

        tabelle.Should().OnlyContain(e => e.BesterRang == e.Rang && e.SchlechtesterRang == e.Rang);
    }

    [Fact]
    public void LigaRaengeSetzen_UneinholbarerVorsprung_LegtDenRangFest()
    {
        // Team 1 hat 6 Punkte und ist fertig, 2 und 3 können mit ihrem einen offenen Spiel höchstens 3 erreichen.
        var tabelle = LigaMitRaengen(_liga, Spiel(1, 2, 3, 0), Spiel(1, 3, 3, 0), Spiel(2, 3));

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 1));
        (Team(tabelle, 2).BesterRang, Team(tabelle, 2).SchlechtesterRang).Should().Be((2, 3));
        (Team(tabelle, 3).BesterRang, Team(tabelle, 3).SchlechtesterRang).Should().Be((2, 3));
    }

    [Fact]
    public void LigaRaengeSetzen_ErreichbarePunktgleichheit_ZaehltAlsVorbeiziehen()
    {
        // Team 1 ist mit 3 Punkten fertig; 2 und 3 können im offenen Spiel beide noch auf 3 kommen (nicht
        // gleichzeitig, aber die Schranken sind bewusst konservativ).
        var tabelle = LigaMitRaengen(_liga, Spiel(1, 2, 1, 0), Spiel(2, 3));

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 3));
    }

    [Fact]
    public void LigaRaengeSetzen_MitUnaufgeloestemPlatzhalterSpiel_SetztKeineRaenge()
    {
        var platzhalter = new Spiel { Spielnummer = 99, HeimMannschaftId = 3, HeimMannschaft = _teams[3], Status = SpielStatus.Geplant };
        Spiel[] spiele = [Spiel(1, 2, 1, 0), platzhalter];
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, []));

        RangPrognose.LigaRaengeSetzen(tabelle, _liga, spiele, _dreiPunkte);

        tabelle.Should().OnlyContain(e => e.BesterRang == null && e.SchlechtesterRang == null);
    }

    [Fact]
    public void LigaRaengeSetzen_SchweizerSystem_RechnetNochNichtGenerierteSpieltageEin()
    {
        // Erster von drei Spieltagen gespielt: jedes Team hat noch zwei Spiele vor sich, die es noch nicht gibt.
        var runde = new TurnierRunde
        {
            Rundenart = Rundenart.SchweizerSystem,
            KonfigurationJson = new RundenKonfiguration(AnzahlSpieltage: 3).ZuJson()
        };

        var tabelle = LigaMitRaengen(runde, Spiel(1, 2, 1, 0, spieltag: 1), Spiel(3, 4, 1, 0, spieltag: 1));

        tabelle.Should().OnlyContain(e => e.BesterRang == 1 && e.SchlechtesterRang == 4);
    }

    [Fact]
    public void LigaRaengeSetzen_SchweizerSystemNachDemLetztenSpieltag_JederRangIstFinal()
    {
        var runde = new TurnierRunde
        {
            Rundenart = Rundenart.SchweizerSystem,
            KonfigurationJson = new RundenKonfiguration(AnzahlSpieltage: 1).ZuJson()
        };

        var tabelle = LigaMitRaengen(runde, Spiel(1, 2, 1, 0, spieltag: 1), Spiel(3, 4, 2, 0, spieltag: 1));

        tabelle.Should().OnlyContain(e => e.BesterRang == e.Rang && e.SchlechtesterRang == e.Rang);
    }

    [Fact]
    public void LigaRaengeSetzen_SchweizerSystemOhneSpieltagAnzahl_SetztKeineRaenge()
    {
        var runde = new TurnierRunde { Rundenart = Rundenart.SchweizerSystem };

        var tabelle = LigaMitRaengen(runde, Spiel(1, 2, 1, 0, spieltag: 1), Spiel(3, 4, 1, 0, spieltag: 1));

        tabelle.Should().OnlyContain(e => e.BesterRang == null && e.SchlechtesterRang == null);
    }

    [Fact]
    public void SicherPositionierteMarkieren_MarkiertNurFeststehendeRaenge()
    {
        var tabelle = LigaMitRaengen(_liga, Spiel(1, 2, 3, 0), Spiel(1, 3, 3, 0), Spiel(2, 3));

        RangPrognose.SicherPositionierteMarkieren(tabelle);

        Team(tabelle, 1).SicherPositioniert.Should().BeTrue();
        Team(tabelle, 2).SicherPositioniert.Should().BeFalse();
        Team(tabelle, 3).SicherPositioniert.Should().BeFalse();
    }

    // ── Gruppe ────────────────────────────────────────────────────────────

    [Fact]
    public void GruppenRaengeSetzen_OhneOffeneSpiele_JederRangIstFinal()
    {
        var gruppe = GruppeMitRaengen(Spiel(1, 2, 2, 0), Spiel(2, 3, 1, 0), Spiel(3, 1, 0, 1));

        gruppe.Tabelle.Should().OnlyContain(e => e.SicherPositioniert && e.BesterRang == e.Rang && e.SchlechtesterRang == e.Rang);
    }

    [Fact]
    public void GruppenRaengeSetzen_VorDemErstenErgebnis_IstFuerJedesTeamNochAllesOffen()
    {
        var gruppe = GruppeMitRaengen(Spiel(1, 2), Spiel(3, 4), Spiel(1, 3), Spiel(2, 4), Spiel(1, 4), Spiel(2, 3));

        gruppe.Tabelle.Should().OnlyContain(e => e.BesterRang == 1 && e.SchlechtesterRang == 4 && !e.SicherPositioniert);
    }

    [Fact]
    public void GruppenRaengeSetzen_MitOffenenSpielen_GrenztDieRaengeJeTeamEin()
    {
        // Team 1 hat alle drei Spiele gewonnen. Dahinter: 2 mit 3 Punkten, 3 und 4 ohne; offen sind 2–4 und 3–4.
        var tabelle = GruppeMitRaengen(
            Spiel(1, 2, 1, 0), Spiel(1, 3, 1, 0), Spiel(1, 4, 1, 0), Spiel(2, 3, 1, 0),
            Spiel(2, 4), Spiel(3, 4)).Tabelle;

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 1));
        Team(tabelle, 1).SicherPositioniert.Should().BeTrue();

        // 2 kann mit einem Sieg Zweiter bleiben, fällt nach einer hohen Niederlage gegen 4 aber bis auf Platz 4;
        // 3 und 4 kommen mit hohen Siegen bis auf Platz 2.
        foreach (int id in new[] { 2, 3, 4 })
        {
            (Team(tabelle, id).BesterRang, Team(tabelle, id).SchlechtesterRang).Should().Be((2, 4));
            Team(tabelle, id).SicherPositioniert.Should().BeFalse();
        }
    }

    [Fact]
    public void GruppenRaengeSetzen_SicherNurWennDerFeststehendeRangDerAktuelleIst()
    {
        // #628: Team 1 wird in jeder Kombination Erster. Steht es im aktuellen Stand woanders (hier künstlich über eine
        // umgekehrte Losreihenfolge, in der App bei ruhendem direktem Vergleich), darf es nicht als sicher gelten –
        // die Platzhalter-Auflösung setzte sonst „1. Gruppe“ mit dem Team auf Rang 1 des aktuellen Stands.
        Spiel[] spiele =
        [
            Spiel(1, 2, 1, 0), Spiel(1, 3, 1, 0), Spiel(1, 4, 1, 0), Spiel(2, 3, 1, 0),
            Spiel(2, 4), Spiel(3, 4)
        ];
        RankingRegel[] umgekehrtesLos = [new() { Regelart = RankingRegelArt.Losentscheid, Sortierrichtung = Sortierrichtung.Absteigend }];
        var gruppe = new GruppenTabelle(1, TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, umgekehrtesLos)));

        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, new(_dreiPunkte, []));

        var team1 = Team(gruppe.Tabelle, 1);
        team1.Rang.Should().Be(4);
        (team1.BesterRang, team1.SchlechtesterRang).Should().Be((1, 1));
        team1.SicherPositioniert.Should().BeFalse();
    }

    [Fact]
    public void GruppenRaengeSetzen_RechnetMitDenRankingRegelnDesRegelwerks()
    {
        // #622: 1 schlägt 3, offen sind 1–2 und 2–3. Team 3 kommt bestenfalls auf 3 Punkte. Ohne Regelset
        // entscheidet bei drei Punktgleichen die Tordifferenz – ein Kantersieg gegen 2 macht 3 zum Ersten. Mit
        // „Punkte, Losentscheid“ zählen Tore nicht, bei Punktgleichheit steht 3 (höchste Id) hinten: bestenfalls Zweiter.
        Spiel[] spiele = [Spiel(1, 3, 1, 0), Spiel(1, 2), Spiel(2, 3)];
        RankingRegel[] punkteUndLos =
        [
            new() { Regelart = RankingRegelArt.Punkte, Sortierrichtung = Sortierrichtung.Absteigend },
            new() { Regelart = RankingRegelArt.Losentscheid, Sortierrichtung = Sortierrichtung.Aufsteigend }
        ];

        var ohneRegeln = GruppeMitRaengen(spiele);
        var mitRegeln = new GruppenTabelle(1, TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, punkteUndLos)));
        RangPrognose.GruppenRaengeSetzen(mitRegeln, spiele, new(_dreiPunkte, punkteUndLos));

        Team(ohneRegeln.Tabelle, 3).BesterRang.Should().Be(1);
        Team(mitRegeln.Tabelle, 3).BesterRang.Should().Be(2);
    }

    [Fact]
    public void GruppenRaengeSetzen_AbgeschlossenOhneErgebnis_ZaehltAlsOffen()
    {
        // #622: wie die Liga-Prognose – was die Tabelle nicht wertet (TabellenRechner.HatErgebnis), steht noch aus.
        var rueckspiel = Spiel(2, 1);
        rueckspiel.Status = SpielStatus.Abgeschlossen;

        var gruppe = GruppeMitRaengen(Spiel(1, 2, 1, 0), rueckspiel);

        gruppe.Tabelle.Should().OnlyContain(e => e.BesterRang == 1 && e.SchlechtesterRang == 2 && !e.SicherPositioniert);
    }

    [Fact]
    public void GruppenRaengeSetzen_MitOffenemPlatz_LaesstDieRaengeOffen()
    {
        // Issue #397: die Spiele des noch unbekannten Teilnehmers fehlen in der Rechnung.
        Spiel[] spiele = [Spiel(1, 2, 2, 0), Spiel(2, 3, 1, 0), Spiel(3, 1, 0, 1)];
        var gruppe = new GruppenTabelle(1, TabellenRechner.TabelleBerechnen(spiele, new(_dreiPunkte, [])))
        {
            OffenePlaetze = ["Sieger Playoff A"]
        };

        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, new(_dreiPunkte, []));

        gruppe.Tabelle.Should().OnlyContain(e => !e.SicherPositioniert && e.BesterRang == null);
    }

    // ── Mutationslücken #617 ────────────────────────────────────────────────────────

    private static IReadOnlyList<TabellenEintrag> LigaMitRegel(PunkteRegel regel, params Spiel[] spiele)
    {
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, new(regel, []));
        RangPrognose.LigaRaengeSetzen(tabelle, _liga, spiele, regel);
        return tabelle;
    }

    [Fact]
    public void LigaRaengeSetzen_GleicheMinimalpunkteWieEigenesMaximum_ZaehlenNichtAlsBesser()
    {
        // Team 1 (3 Punkte) und Team 2 (3 Punkte) sind fertig, 3 und 4 spielen noch gegeneinander.
        // Team 2 hat Minimum 3 = Maximum von Team 1: nicht strikt besser, bester Rang bleibt 1.
        // Schlechtester Rang: 2 (3 = 3), 3 und 4 (je höchstens 3) können mindestens gleichziehen → 4.
        var tabelle = LigaMitRaengen(_liga, Spiel(1, 3, 1, 0), Spiel(2, 4, 1, 0), Spiel(3, 4));

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 4));
    }

    [Fact]
    public void LigaRaengeSetzen_MindestpunkteJeSpielGehenInDieSchrankenEin()
    {
        // Regel 3/2/1: höchstens 3, mindestens 1 Punkt je Spiel.
        // 1 schlug 4 (3 Punkte), 2 schlug 3 (3), 3 und 4 haben je 1; offen sind 1–2 und 1–3.
        // Schranken (Punkte + offene Spiele × 1 bzw. × 3): 1 = 5..9, 2 = 4..6, 3 = 2..4, 4 = 1..1.
        // Schlechtester Rang von 1: nur Team 2 kann 5 erreichen (6) → 2. Bester Rang: 1.
        var regel = new PunkteRegel { PunkteFuerSieg = 3, PunkteFuerUnentschieden = 2, PunkteFuerNiederlage = 1 };

        var tabelle = LigaMitRegel(regel, Spiel(1, 4, 1, 0), Spiel(2, 3, 1, 0), Spiel(1, 2), Spiel(1, 3));

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 2));
    }

    [Fact]
    public void LigaRaengeSetzen_HoechstpunkteJeSpielNehmenDasMaximumAllerDreiWerte()
    {
        // Regel Sieg 1 / Remis 2 / Niederlage 0: höchstens 2 Punkte je Spiel (ein Remis zählt am meisten).
        // 1 gewann gegen 3 und 4 (2 Punkte), ist fertig; 2 und 3 spielen noch gegeneinander (je 0 + 2 = höchstens 2; Team 4 bleibt bei 0).
        // Beide können also mit 2 Punkten gleichziehen → schlechtester Rang von 1 ist 3, nicht 1.
        var regel = new PunkteRegel { PunkteFuerSieg = 1, PunkteFuerUnentschieden = 2, PunkteFuerNiederlage = 0 };

        var tabelle = LigaMitRegel(regel, Spiel(1, 3, 1, 0), Spiel(1, 4, 1, 0), Spiel(2, 3));

        (Team(tabelle, 1).BesterRang, Team(tabelle, 1).SchlechtesterRang).Should().Be((1, 3));
    }

    [Fact]
    public void GruppenRaengeSetzen_SchlechtesterRangBrauchtErgebnisDesZweitenFremdspiels()
    {
        // Team 1 hat dreimal Remis gespielt (3 Punkte), die übrigen je einen Punkt; offen sind 2–3, 3–4 und 2–4.
        // Schlechtester Rang 4 nur, wenn alle drei anderen über 3 Punkte kommen: 2 schlägt 3, 3 schlägt 4, 4 schlägt 2
        // (je 1 + 3 = 4 Punkte). Dafür muss das dritte Spiel (2–4) ein Auswärtssieg sein, nicht der Heimsieg.
        var tabelle = GruppeMitRaengen(
            Spiel(1, 2, 0, 0), Spiel(1, 3, 0, 0), Spiel(1, 4, 0, 0),
            Spiel(2, 3), Spiel(3, 4), Spiel(2, 4)).Tabelle;

        Team(tabelle, 1).SchlechtesterRang.Should().Be(4);
    }
}
