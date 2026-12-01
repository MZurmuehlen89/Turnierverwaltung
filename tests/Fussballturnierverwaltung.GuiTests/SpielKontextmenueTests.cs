using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Rechtsklick auf ein Spiel der Spielliste (#662, K1–K3): welche Einträge das Menü anbietet, wohin sie
/// führen und was „Ergebnis löschen“ in den Folgerunden anrichtet. Die Kaskade selbst prüfen die Unit-Tests
/// (<c>PlatzhalterKaskadeServiceTests</c>); hier geht es nur um die Verdrahtung des Menüs. Eigene Klasse und damit
/// eigene App-Sitzung, siehe <see cref="HandTurnier"/>.</summary>
public sealed class SpielKontextmenueTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private SpielMenue? _offenesMenue;

    /// <summary>K1 + K2: Ein ungespieltes Spiel bietet „Ergebnis eingeben“ an, „Ergebnis löschen“ und „Spielverlauf
    /// ansehen“ sind gesperrt und nennen den Grund. Ein simuliertes Spiel bietet „Ergebnis ändern“ und „Spielverlauf
    /// ansehen“ an, beide führen zu diesem Spiel.</summary>
    [Fact]
    public void Spielliste_MenueFolgtDemZustandDesSpiels()
    {
        var turnier = GruppenphaseAuslosen();
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(GRUPPENPHASE);
        var spieltag = spielplan.SpieltagWaehlen(1);
        var ungespielt = spieltag[1];
        // ein anderes Spiel ist vorher gewählt: das Menü muss das angeklickte Spiel wählen, nicht das alte behalten
        spielplan.SpielWaehlen(spieltag[0].Heim, spieltag[0].Auswaerts);

        // K1: ohne Ergebnis
        var menue = _offenesMenue = spielplan.Kontextmenue(ungespielt.Heim, ungespielt.Auswaerts);
        menue.IstAktiv(SpielMenue.ERGEBNIS_EINGEBEN).Should().BeTrue();
        menue.GesperrterText(SpielMenue.ERGEBNIS_LOESCHEN).Should().Be("Ergebnis löschen (noch kein Ergebnis)");
        menue.GesperrterText(SpielMenue.SPIELVERLAUF_ANSEHEN).Should().Be("Spielverlauf ansehen (noch kein Ergebnis)");
        menue.Waehlen(SpielMenue.ERGEBNIS_EINGEBEN);
        Wait.Until(() => spielplan.IstGewaehlt(ungespielt.Heim, ungespielt.Auswaerts) && spielplan.CursorImTorfeld,
            Wait.DefaultTimeout, "„Ergebnis eingeben“ führt zum Spiel, der Cursor steht im Torfeld");
        menue.Schliessen();

        // K2: mit Ergebnis
        spielplan.Simulieren(Spielmenge.Spieltag, TEAMS / 2);
        var gespielt = spielplan.SpieltagWaehlen(1).First(s => s.IstGespielt);
        menue = _offenesMenue = spielplan.Kontextmenue(gespielt.Heim, gespielt.Auswaerts);
        menue.Eintraege.Should().Contain(e => e.StartsWith(SpielMenue.ERGEBNIS_AENDERN))
            .And.NotContain(e => e.StartsWith(SpielMenue.ERGEBNIS_EINGEBEN));
        menue.IstAktiv(SpielMenue.ERGEBNIS_LOESCHEN).Should().BeTrue();
        menue.Waehlen(SpielMenue.ERGEBNIS_AENDERN);
        Wait.Until(() => spielplan.IstGewaehlt(gespielt.Heim, gespielt.Auswaerts) && spielplan.CursorImTorfeld,
            Wait.DefaultTimeout, "„Ergebnis ändern“ führt zum Spiel, der Cursor steht im Torfeld");
        spielplan.HeimToreDerLeiste.Should().Be(Spielstand.Tore(gespielt.Ergebnis)!.Value.Heim.ToString());
        menue.Schliessen();

        menue = _offenesMenue = spielplan.Kontextmenue(gespielt.Heim, gespielt.Auswaerts);
        menue.Waehlen(SpielMenue.SPIELVERLAUF_ANSEHEN);
        var bericht = turnier.SimulationNachSprung().BerichtAbwarten(gespielt.Heim, gespielt.Auswaerts);
        bericht.Kopf.Tore.Should().Be(Spielstand.Tore(gespielt.Ergebnis), "der Spielverlauf gehört zu diesem Spiel");
    }

    /// <summary>K3: „Ergebnis löschen“ an einem Halbfinale, dessen Sieger im gespielten Finale steht, fragt mit Hinweis
    /// auf die Folgerunde nach. Abgelehnt bleibt alles; bestätigt ist das Ergebnis weg und das Finale zeigt wieder den
    /// Platzhalter ohne Ergebnis.</summary>
    [Fact]
    public void ErgebnisLoeschen_MitFolgerunde_FragtNachUndSetztDenPlatzhalterZurueck()
    {
        var turnier = GruppenphaseAuslosen();
        turnier.RundeSimulieren(GRUPPENPHASE, SPIELE_GRUPPENPHASE);
        turnier.RundeSimulieren(HALBFINALE, 2);
        turnier.RundeSimulieren(FINALE, 1);
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(HALBFINALE);
        var spiel = spielplan.Spiele()[0];
        spiel.IstGespielt.Should().BeTrue();

        // abgelehnt
        var menue = _offenesMenue = spielplan.Kontextmenue(spiel.Heim, spiel.Auswaerts);
        menue.Waehlen(SpielMenue.ERGEBNIS_LOESCHEN);
        var dialog = spielplan.LoeschenRueckfrage();
        var texte = dialog.Element.FindAllDescendants().Select(e => e.NameOrEmpty()).Where(t => t.Length > 0).ToList();
        texte.Should().Contain(t => t.Contains("Folgerunden"), "die Rückfrage nennt die Auswirkung auf die Folgerunde");
        dialog.Close();
        spielplan.Fortschritt.Gespielt.Should().Be(SPIELE_GESAMT, "abgelehnt bleibt alles unverändert");

        // bestätigt
        menue = _offenesMenue = spielplan.Kontextmenue(spiel.Heim, spiel.Auswaerts);
        menue.Waehlen(SpielMenue.ERGEBNIS_LOESCHEN);
        spielplan.LoeschenRueckfrage().Confirm();
        Wait.Until(() => spielplan.Fortschritt.Gespielt == SPIELE_GESAMT - 2, Wait.DefaultTimeout,
            "Halbfinale und Finale ohne Ergebnis");
        app.Hauptfenster.WarteBisRuhig();
        spielplan.Spiele()[0].IstGespielt.Should().BeFalse();

        spielplan.RundeWaehlen(FINALE);
        var finale = spielplan.Spiele().Should().ContainSingle().Subject;
        finale.IstGespielt.Should().BeFalse();
        new[] { finale.Heim, finale.Auswaerts }.Should().Contain(t => t.StartsWith("Sieger Halbfinale"),
            "der Platz des gelöschten Halbfinals zeigt wieder den Platzhalter");
    }

    public void Dispose()
    {
        _offenesMenue?.Schliessen();
        app.BeiFehlschlagBelegeSichern();
    }

    private TurnierdurchfuehrungSeite GruppenphaseAuslosen()
    {
        Aufbauen(app.Hauptfenster, EindeutigerName());
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen();
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(GRUPPENPHASE);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();
        return turnier;
    }
}
