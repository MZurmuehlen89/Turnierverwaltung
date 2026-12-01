using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>„Ergebnis löschen“ im Spielmenü (#662, K3): die Rückfrage mit Hinweis auf die Folgerunde und was bestätigt
/// bzw. abgelehnt daraus folgt. Die Kaskade selbst prüfen die Unit-Tests (<c>PlatzhalterKaskadeServiceTests</c>); hier
/// geht es nur um die Verdrahtung des Menüs. Eigene Klasse und damit eigene App-Sitzung, siehe <see cref="HandTurnier"/>.</summary>
public sealed class SpielKontextmenueLoeschenTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private SpielMenue? _offenesMenue;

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
