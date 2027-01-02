using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Tabelle.EntscheidungsspielTestdaten;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>#484 K3, K6, K10: Wie ein Entscheidungsspiel die Tabelle ordnet und wann ein Platz sicher ist.</summary>
public class EntscheidungsspielWertungTests
{
    private static readonly Entscheidungsspielrahmen _titel = new(
        [], LigaOhneUebergang: true, [Regel(EntscheidungsspielAnlass.Titel)]);

    private static int[] Reihenfolge(IReadOnlyList<TabellenEintrag> tabelle) => [.. tabelle.Select(e => e.Mannschaft.Id)];

    [Fact]
    public void Sieger_StehtVorDemVerlierer_OhneDassDasSpielZaehlt()
    {
        var ohne = TabellenRechner.TabelleBerechnen(ZweiGleichstaende(), LigaRegeln(_titel));
        var mit = TabellenRechner.TabelleBerechnen(
            [.. ZweiGleichstaende(), Entscheidungsspiel(1, 1, 2, 0, 3)], LigaRegeln(_titel));

        Reihenfolge(ohne).Should().Equal(1, 2, 3, 4);
        Reihenfolge(mit).Should().Equal(2, 1, 3, 4);
        var zaehlwerte = (TabellenEintrag e) => (e.Spiele, e.Siege, e.Unentschieden, e.Niederlagen, e.Tore, e.Gegentore, e.Punkte);
        mit.OrderBy(e => e.Mannschaft.Id).Select(zaehlwerte).Should().Equal(ohne.OrderBy(e => e.Mannschaft.Id).Select(zaehlwerte));
    }

    [Theory]
    [InlineData(TabellenAnsicht.Heimtabelle)]
    [InlineData(TabellenAnsicht.Auswaertstabelle)]
    [InlineData(TabellenAnsicht.Rueckrunde)]
    public void Teilansichten_KennenDasEntscheidungsspielNicht(TabellenAnsicht ansicht)
    {
        var entscheidung = Entscheidungsspiel(1, 1, 2, 0, 3);
        entscheidung.IstRueckspiel = true;

        var ohne = TabellenRechner.TabelleDerAnsichtBerechnen(ZweiGleichstaende(), ansicht, LigaRegeln(_titel));
        var mit = TabellenRechner.TabelleDerAnsichtBerechnen([.. ZweiGleichstaende(), entscheidung], ansicht, LigaRegeln(_titel));

        mit.Select(e => (e.Mannschaft.Id, e.Spiele)).Should().Equal(ohne.Select(e => (e.Mannschaft.Id, e.Spiele)));
    }

    [Fact]
    public void Tabellenverlauf_ZaehltDasSpielNicht()
    {
        var spiele = ZweiGleichstaende();
        foreach (var spiel in spiele)
            spiel.Spieltag = 1;

        var verlauf = TabellenVerlaufRechner.Berechnen(null, [.. spiele, Entscheidungsspiel(1, 1, 2, 0, 3)], LigaRegeln(_titel));

        verlauf.Spieltage.Should().Equal([1]);
        verlauf.Mannschaften[0].Mannschaft.Id.Should().Be(1);
        verlauf.Mannschaften[0].Punkte.Single().Spiele.Should().Be(3);
    }

    // ── K10: Torquotient (WM 1958) ────────────────────────────────────────

    private static TabellenRegeln Wm1958 => new(
        DreiPunkte,
        Regeln(RankingRegelArt.Punkte, RankingRegelArt.Entscheidungsspiel, RankingRegelArt.Torquotient,
               RankingRegelArt.Losentscheid),
        Entscheidungsspiele: _titel);

    [Fact]
    public void RemisImEntscheidungsspiel_EntscheidetDerTorquotient()
    {
        // Beide 3 Punkte: Team 1 mit 4:2, Team 2 mit 3:1 Toren.
        Spiel[] spiele = [Spiel(1, 3, 4, 2), Spiel(2, 4, 3, 1), Entscheidungsspiel(1, 2, 1, 1, 1)];

        Reihenfolge(TabellenRechner.TabelleBerechnen(spiele, Wm1958)).Take(2).Should().Equal(2, 1);
    }

    [Fact]
    public void Torquotient_OhneGegentore_IstUnendlich()
    {
        Spiel[] spiele = [Spiel(1, 3, 9, 1), Spiel(2, 4, 1, 0)];

        Reihenfolge(TabellenRechner.TabelleBerechnen(spiele, Wm1958)).Take(2).Should().Equal(2, 1);
    }

    // ── K6: offene Plätze ─────────────────────────────────────────────────

    private static IReadOnlyList<TabellenEintrag> MitRaengen(params Spiel[] spiele)
    {
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, LigaRegeln(_titel));
        RangPrognose.LigaRaengeSetzen(
            tabelle, new TurnierRunde { Rundenart = Rundenart.Liga }, spiele, DreiPunkte, _titel.Grenzen(null, tabelle.Count));
        RangPrognose.SicherPositionierteMarkieren(tabelle);
        return tabelle;
    }

    [Fact]
    public void AusstehendesEntscheidungsspiel_LaesstBeidePlaetzeOffen()
    {
        var tabelle = MitRaengen([.. ZweiGleichstaende(), Entscheidungsspiel(1, 1, 2)]);

        tabelle.Take(2).Should().AllSatisfy(e =>
        {
            e.PlatzOffen.Should().BeTrue();
            e.SicherPositioniert.Should().BeFalse();
            (e.BesterRang, e.SchlechtesterRang).Should().Be((1, 2));
        });
        tabelle.Skip(2).Should().AllSatisfy(e => e.PlatzOffen.Should().BeFalse());
    }

    [Fact]
    public void GespieltesEntscheidungsspiel_LegtDiePlaetzeFest()
    {
        var tabelle = MitRaengen([.. ZweiGleichstaende(), Entscheidungsspiel(1, 1, 2, 0, 1)]);

        tabelle.Take(2).Should().AllSatisfy(e => e.SicherPositioniert.Should().BeTrue());
    }

    [Fact]
    public void BeiZweiGrenzen_SchliesstEinErgebnisNurSeineEigene()
    {
        var zweiRegeln = new Entscheidungsspielrahmen(
            [Abstieg(4)], LigaOhneUebergang: true,
            [Regel(EntscheidungsspielAnlass.Titel), Regel(EntscheidungsspielAnlass.Abstieg)]);
        Spiel[] spiele = [.. ZweiGleichstaende(), Entscheidungsspiel(1, 1, 2, 0, 1), Entscheidungsspiel(3, 3, 4)];
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, LigaRegeln(zweiRegeln));

        RangPrognose.LigaRaengeSetzen(
            tabelle, new TurnierRunde { Rundenart = Rundenart.Liga }, spiele, DreiPunkte, zweiRegeln.Grenzen(null, tabelle.Count));

        tabelle.Select(e => e.PlatzOffen).Should().Equal(false, false, true, true);
        EntscheidungsspielTrennung.Paarungen(spiele)[0].Spielt(1, 3).Should().BeFalse();
        EntscheidungsspielTrennung.Paarungen(spiele)[0].Spielt(3, 2).Should().BeFalse();
    }

    [Fact]
    public void Gruppe_VorDemLetztenSpiel_IstKeinPlatzSicherDenEinEntscheidungsspielKippenKann()
    {
        // Team 1 ist durch und hat 3:0 gegen 3; Team 2 kann mit 3:0 gegen 4 genau gleichziehen.
        Spiel[] spiele = [Spiel(1, 3, 3, 0, 1), Spiel(2, 4, gruppe: 1)];
        var regeln = LigaRegeln(_titel);
        var gruppe = GruppenRechner.GruppenTabelleBerechnen(1, spiele, bisSpieltag: null, regeln);

        RangPrognose.GruppenRaengeSetzen(gruppe, spiele, regeln);

        gruppe.Tabelle.Single(e => e.Mannschaft.Id == 1).SicherPositioniert.Should().BeFalse();
    }
}
