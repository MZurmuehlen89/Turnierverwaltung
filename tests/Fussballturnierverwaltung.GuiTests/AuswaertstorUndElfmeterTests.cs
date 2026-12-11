using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>K.-o. mit Hin- und Rückspiel (#532), mit von Hand eingetragenen Ergebnissen. Wer nach Auswärtstoren oder im
/// Elfmeterschießen weiterkommt und wie das Finale daraus entsteht, prüft <c>HinRueckspielAblaufTests</c> als
/// Unit-Test (#775); hier bleibt die Verdrahtung der Ergebnis-Eingabe: Ein Rückspiel mit Verlängerung und
/// Elfmeterschießen eintragen, der Spielplan zeigt den Hinweis „i.E.“.</summary>
public sealed class AuswaertstorUndElfmeterTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string HALBFINALE = "Halbfinale";
    private const string FINALE = "Finale";

    [Fact]
    public void Rueckspiel_MitElfmeterschiessenEintragen_ZeigtDenHinweisImSpielplan()
    {
        var turnier = TurnierAufbauen();

        var paare = Spielstand.HinUndRueckspiele(turnier.SpieleDerRunde(HALBFINALE));
        paare.Should().HaveCount(2, "zwei Paarungen mit Hin- und Rückspiel");
        var elfmeter = paare[0];

        var spielplan = turnier.Spielplan();
        // Gesamt 1:1, auswärts je 0 → Verlängerung ohne Tor, Elfmeterschießen 3:4 aus Sicht des Rückspiel-Gastgebers.
        spielplan.ErgebnisEintragen(elfmeter.Hin.Heim, elfmeter.Hin.Auswaerts, (1, 0));
        spielplan.ErgebnisEintragen(elfmeter.Rueck.Heim, elfmeter.Rueck.Auswaerts, (1, 0),
            nachVerlaengerung: (1, 0), elfmeter: (3, 4));

        var rueckspiel = Spielstand.HinUndRueckspiele(turnier.SpieleDerRunde(HALBFINALE))
            .Single(p => p.Rueck.Heim == elfmeter.Rueck.Heim).Rueck;
        rueckspiel.Zusatz.Should().Contain("i.E. 3:4");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private TurnierdurchfuehrungSeite TurnierAufbauen()
    {
        string name = HandTurnier.EindeutigerName();
        // Turnier und Auslosung der Halbfinals entstehen über die Dienste (#780); geprüft wird die Ergebnis-Eingabe.
        HandTurnier.HalbfinaleUndFinalePerDienstAufbauen(app.Aufbau, name, HandTurnier.REGELWERK, mitRueckspiel: true);
        app.Aufbau.AuslosungDurchfuehren(name, HALBFINALE, Auslosungsart.Zufall, MiniTurnier.RANGLISTE);
        return app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name);
    }
}
