using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Ein von Hand aufgebautes Turnier lässt sich auslosen und spielen (#531). Eigene Klasse und damit
/// eigene App-Sitzung, siehe <see cref="HandTurnier"/>. Die Fachinvarianten (Halbfinale über Kreuz, je Gruppe zwei
/// Teams weiter, Finale aus den Halbfinalsiegern) prüft <c>GruppenUndKoAblaufTests</c> als Unit-Test (#775); hier
/// bleibt die Verdrahtung: Das vorbelegte Halbfinale füllt sich nach der Gruppenphase mit echten Teams.</summary>
public sealed class TurnierVonHandAblaufTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    /// <summary>Gruppenphase auslosen und simulieren: Das vorbelegte Halbfinale zeigt danach vier Teams statt
    /// Platzhalter und lässt sich simulieren.</summary>
    [Fact]
    public void VonHandAufgebaut_LaesstSichAuslosenUndHalbfinaleFuelltSich()
    {
        string name = EindeutigerName();
        Aufbauen(app.Hauptfenster, name);

        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen();
        turnier.GewaehltesTurnier.Should().Be(name);
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(GRUPPENPHASE);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();

        RundeSimulieren(turnier, GRUPPENPHASE, SPIELE_GRUPPENPHASE);
        var halbfinale = RundeSimulieren(turnier, HALBFINALE, 2);

        halbfinale.Should().HaveCount(2).And.OnlyContain(s => s.IstGespielt && s.Sieger != null);
        halbfinale.SelectMany(s => new[] { s.Heim, s.Auswaerts }).Should().OnlyHaveUniqueItems("vier verschiedene Teams");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private static IReadOnlyList<SpielZeile> RundeSimulieren(TurnierdurchfuehrungSeite turnier, string runde, int anzahl)
    {
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(runde);
        spielplan.Spiele().Should().HaveCount(anzahl, $"{runde} hat vor der Simulation {anzahl} Spiel(e)");
        spielplan.RundeSimulieren(anzahl);
        return spielplan.Spiele();
    }
}
