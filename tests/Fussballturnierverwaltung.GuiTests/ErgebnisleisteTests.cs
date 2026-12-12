using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Ergebnis-Leiste unter der Spielliste (#391): Silver-Goal-Haken und Losentscheid von Hand, dazu die Leiste bei
/// einem Spiel mit Platzhaltern (AK7b). Welche Zeilen die Leiste wann zeigt (Verlängerung, Haken, Elfmeterschießen, Los),
/// wann Speichern gesperrt ist und was ein gespeichertes Ergebnis wieder öffnet, prüft <c>ErgebnisFormularViewModelTests</c>
/// (#782); die Kürzel in der Spielliste prüft <c>SpielErgebnisFormatiererTests</c>. Je Regelwerk ein von Hand aufgebautes
/// Turnier: Halbfinale (4 Teams, zufällig ausgelost) → Finale. Die Ergebnisse werden von Hand eingetragen – eine Simulation
/// träfe die Fälle nur zufällig. Das Elfmeterschießen belegt <c>AuswaertstorUndElfmeter</c>.</summary>
public sealed class ErgebnisleisteTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string HALBFINALE = "Halbfinale";
    private const string FINALE = "Finale";

    private const string SILVER_GOAL = "UEFA EM 2004 (Silver Goal)";
    private const string VERLAENGERUNG_LOS = "FIFA WM 1958–1970 (Verlängerung + Los)";

    // AK2, AK6, AK7a
    [Fact]
    public void SilverGoal_HakenWirdGespeichertUndBeimOeffnenAngezeigt()
    {
        var (spielplan, halbfinale) = TurnierAufbauen(SILVER_GOAL);
        var leiste = spielplan.Leiste();

        leiste.ZeigtAuswahlHinweis.Should().BeTrue("ohne gewähltes Spiel bleibt die Leiste mit Hinweis stehen (AK6)");

        var silverGoal = halbfinale[0];
        spielplan.SpielWaehlen(silverGoal.Heim, silverGoal.Auswaerts);
        leiste.ToreSetzen(Ergebnisleiste.TORE, (1, 1));
        leiste.WarteAufZeile(Ergebnisleiste.VERLAENGERUNG, sichtbar: true);
        leiste.ToreSetzen(Ergebnisleiste.VERLAENGERUNG, (2, 1));
        Wait.Until(() => leiste.ZeigtSilverGoalHaken, Wait.DefaultTimeout, "Silver-Goal-Haken");
        leiste.SilverGoalHaken(true);
        leiste.Speichern();

        Zeile(spielplan.Spiele(), silverGoal).Zusatz.Should().Contain("S.G.", "mit Haken gilt Silver Goal (AK2)");

        spielplan.SpielWaehlen(silverGoal.Heim, silverGoal.Auswaerts);
        leiste.SilverGoalAngehakt.Should().BeTrue("ein gespeichertes S.G. öffnet mit gesetztem Haken (AK7a)");
    }

    // AK7b, AK8, AK9
    [Fact]
    public void Losentscheid_NachTorloserVerlaengerung()
    {
        var (spielplan, halbfinale) = TurnierAufbauen(VERLAENGERUNG_LOS);
        var leiste = spielplan.Leiste();
        var (los, regulaer) = (halbfinale[0], halbfinale[1]);

        // AK7b: Das Finale besteht noch aus Platzhaltern, die Leiste zeigt dafür keine Eingabefelder
        spielplan.RundeWaehlen(FINALE);
        var platzhalterspiel = spielplan.Spiele().Should().ContainSingle().Subject;
        spielplan.SpielWaehlen(platzhalterspiel.Heim, platzhalterspiel.Auswaerts, platzhalter: true);
        leiste.ZeigtEingabe.Should().BeFalse("ein Spiel mit Platzhaltern zeigt keine Eingabefelder (AK7b)");
        spielplan.RundeWaehlen(HALBFINALE);

        spielplan.SpielWaehlen(los.Heim, los.Auswaerts);
        leiste.ToreSetzen(Ergebnisleiste.TORE, (0, 0));
        leiste.ToreSetzen(Ergebnisleiste.VERLAENGERUNG, (0, 0));
        Wait.Until(() => leiste.ZeigtLos, Wait.DefaultTimeout, "Zeile „Los fiel auf“");
        leiste.LosFielAuf(heim: false);
        leiste.Speichern();

        spielplan.ErgebnisEintragen(regulaer.Heim, regulaer.Auswaerts, (2, 0));

        Zeile(spielplan.Spiele(), los).Zusatz.Should().Contain("n.V., Los");
        spielplan.RundeWaehlen(FINALE);
        var finalspiel = spielplan.Spiele().Should().ContainSingle().Subject;
        new[] { finalspiel.Heim, finalspiel.Auswaerts }.Should().BeEquivalentTo([los.Auswaerts, regulaer.Heim],
            "ins Finale kommt, auf wen das Los fiel – nicht stillschweigend das Auswärtsteam (AK9)");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private static SpielZeile Zeile(IReadOnlyList<SpielZeile> spiele, SpielZeile gesucht) =>
        spiele.Single(s => s.Heim == gesucht.Heim && s.Auswaerts == gesucht.Auswaerts);

    /// <summary>Turnier mit dem Standard-Regelwerk <paramref name="regelwerk"/>, Halbfinale ausgelost; liefert den
    /// Spielplan mit gewähltem Halbfinale und dessen beide Spiele.</summary>
    private (SpielplanReiter Spielplan, IReadOnlyList<SpielZeile> Halbfinale) TurnierAufbauen(string regelwerk)
    {
        string name = HandTurnier.EindeutigerName();
        // Turnier und Auslosung der Halbfinals entstehen über die Dienste (#780); geprüft wird die Ergebnis-Leiste.
        HandTurnier.HalbfinaleUndFinalePerDienstAufbauen(app.Aufbau, name, regelwerk);
        app.Aufbau.AuslosungDurchfuehren(name, HALBFINALE, Auslosungsart.Zufall, MiniTurnier.RANGLISTE);
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name);

        var halbfinale = turnier.SpieleDerRunde(HALBFINALE);
        halbfinale.Should().HaveCount(2);
        return (turnier.Spielplan(), halbfinale);
    }
}
