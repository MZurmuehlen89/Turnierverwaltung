using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Auslosungsart „Gruppensieger vs. Zweite“ und K.-o. mit Hin- und Rückspiel (#532), an der Vorlage „UEFA
/// Nations League Liga A“: Gruppenphase (4×4, Hin- und Rückspiel) → Viertelfinale Gruppensieger gegen Zweite mit
/// Hin- und Rückspiel. Wer gegen wen spielt, wer Heimrecht hat und wer weiterkommt, prüfen als Unit-Test
/// <c>NationsLeagueAuslosungTests</c> und <c>HinRueckspielAblaufTests</c> (#775); hier bleibt die Verdrahtung: Die
/// Töpfe des Viertelfinales füllen sich aus den Gruppentabellen, die Auslosung erzeugt die acht Spiele.</summary>
public sealed class GruppensiegerGegenZweiteTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORLAGE = "UEFA Nations League Liga A";
    private const string VARIANTE = "16 Teams · ab 2024/25";
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string VIERTELFINALE = "Viertelfinale";

    /// <summary>16 UEFA-Nationalmannschaften; die Vorlage lässt nur Nationalmannschaften der UEFA zu.</summary>
    private static readonly string[] _nationen =
    [
        "Spanien", "Frankreich", "England", "Portugal", "Belgien", "Niederlande", "Italien", "Deutschland",
        "Kroatien", "Schweiz", "Dänemark", "Österreich", "Ungarn", "Serbien", "Polen", "Schottland",
    ];

    [Fact]
    public async Task Viertelfinale_LostAusDenGruppentabellenAchtSpieleAus()
    {
        string rangliste = await TestRanglisten.NationenAnlegenAsync(datenbank, _nationen);
        string name = app.Hauptfenster.TurnierAusVorlageErstellen(VORLAGE, VARIANTE);
        // Die Gruppenphase lost sonst nach der FIFA-Weltrangliste (#579): als Standard-Rangliste der Runde und über die
        // UEFA-Quote (#574), die ihre Plätze aus der Rangliste des Verbands füllt.
        await TestTurniere.StandardRanglisteEntfernenAsync(datenbank, name);
        await TestTurniere.QuotenEntfernenAsync(datenbank, name);
        // Die Gruppenphase entsteht über die Dienste (#780); geprüft wird das Viertelfinale und die Anzeige der Tabellen.
        app.Aufbau.AuslosungDurchfuehren(name, GRUPPENPHASE, rangliste: rangliste);
        app.Aufbau.RundeSimulieren(name, GRUPPENPHASE);
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name);
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(GRUPPENPHASE);
        var tabellen = spielplan.GruppenTabellen();

        AuslosungDurchfuehren(turnier, VIERTELFINALE, rangliste);
        var viertelfinale = turnier.SpieleDerRunde(VIERTELFINALE);

        tabellen.Should().HaveCount(4, "die Gruppentabellen stehen neben dem Spielplan der Gruppenphase");
        viertelfinale.Should().HaveCount(8, "vier Paarungen mit Hin- und Rückspiel")
            .And.OnlyContain(s => _nationen.Contains(s.Heim) && _nationen.Contains(s.Auswaerts), "die Platzhalter sind aufgelöst");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    /// <summary>Die Topfanzahl stellt die App zur Art passend ein (#564). Die Töpfe des Viertelfinales füllen sich nach
    /// Gruppenplatz (#565).</summary>
    private static void AuslosungDurchfuehren(TurnierdurchfuehrungSeite turnier, string runde, string rangliste)
    {
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(runde);
        auslosung.RanglisteWaehlen(rangliste);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();
    }
}
