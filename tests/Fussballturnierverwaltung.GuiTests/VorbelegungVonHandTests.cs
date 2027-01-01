using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Vorbelegung einer Runde mit fest vorgegebener Paarung (#531). Eigene Klasse und damit eigene App-Sitzung,
/// siehe <see cref="HandTurnier"/>.</summary>
public sealed class VorbelegungVonHandTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    /// <summary>Vorbelegung des Halbfinales: Teams per Doppelklick setzen und per Rechtsklick wieder herausnehmen,
    /// abschließen, zurücksetzen. Abgeschlossen steht der Spielplan des Halbfinales mit den gesetzten Paarungen da.</summary>
    [Fact]
    public void Vorbelegung_SetzenEntfernenAbschliessenZuruecksetzen()
    {
        string name = EindeutigerName();
        RundenPerDienstAufbauen(app.Aufbau, name);
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var vorbelegung = turniere.Vorbelegung();
        vorbelegung.RundeWaehlen(HALBFINALE);
        vorbelegung.Plaetze.Should().Equal(Enumerable.Repeat(VorbelegungReiter.FREI, 4));
        vorbelegung.Verfuegbar.Should().BeEquivalentTo(KreuzPaarungen);

        foreach (var platzhalter in KreuzPaarungen)
            vorbelegung.Platzieren(platzhalter);
        vorbelegung.PlaetzeAbwarten(KreuzPaarungen).Should().Equal(KreuzPaarungen);
        vorbelegung.Verfuegbar.Should().BeEmpty();

        vorbelegung.Entfernen(KreuzPaarungen[1]);
        string[] nachEntfernen = [KreuzPaarungen[0], VorbelegungReiter.FREI, KreuzPaarungen[2], KreuzPaarungen[3]];
        vorbelegung.PlaetzeAbwarten(nachEntfernen).Should().Equal(nachEntfernen);
        vorbelegung.Verfuegbar.Should().Equal(KreuzPaarungen[1]);
        vorbelegung.Platzieren(KreuzPaarungen[1]);
        vorbelegung.Abschliessen();

        var spielplan = app.Hauptfenster.TurnierdurchfuehrungOeffnen().Spielplan();
        spielplan.RundeWaehlen(HALBFINALE);
        spielplan.Spiele().Select(s => (s.Heim, s.Auswaerts)).Should().Equal(
            (KreuzPaarungen[0], KreuzPaarungen[1]), (KreuzPaarungen[2], KreuzPaarungen[3]));

        vorbelegung = app.Hauptfenster.TurniereOeffnen().Vorbelegung();
        vorbelegung.RundeWaehlen(HALBFINALE);
        vorbelegung.AbweichungVomAbschluss().Should().BeEmpty();
        vorbelegung.Zuruecksetzen();
        vorbelegung.Verfuegbar.Should().BeEquivalentTo(KreuzPaarungen);
    }

    /// <summary>Direkt nach dem Rundenwechsel darf die Befehlsleiste keinen Knopf der vorigen Runde mehr auslösen (#746):
    /// Bis zum verzögerten Neuaufbau setzte „Zurücksetzen“ das abgeschlossene Halbfinale zurück, obwohl schon das Finale
    /// gewählt war.</summary>
    [Fact]
    public void Rundenwechsel_AlterZuruecksetzenKnopf_LaesstDieVorigeRundeAbgeschlossen()
    {
        string name = EindeutigerName();
        RundenPerDienstAufbauen(app.Aufbau, name, finaleFestVorgegeben: true);
        app.Aufbau.VorbelegungAbschliessen(name, HALBFINALE,
            [(KreuzPaarungen[0], KreuzPaarungen[1]), (KreuzPaarungen[2], KreuzPaarungen[3])]);
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var vorbelegung = turniere.Vorbelegung();
        vorbelegung.RundeWaehlen(HALBFINALE);
        vorbelegung.AbweichungVomAbschluss().Should().BeEmpty();

        vorbelegung.RundeWaehlenUndAltesZuruecksetzenAusloesen(FINALE);

        vorbelegung.RundeWaehlen(HALBFINALE);
        vorbelegung.AbweichungVomAbschluss().Should().BeEmpty();
        vorbelegung.Plaetze.Should().Equal(KreuzPaarungen);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
