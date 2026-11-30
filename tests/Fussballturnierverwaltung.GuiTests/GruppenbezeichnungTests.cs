using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Gruppenbezeichnung bei zwei Gruppenphasen (#710), an der Vorlage „FIFA WM · 16 Teams · 1974–1978“: Die
/// Vorrunde heißt Gruppe 1–4, die Zwischenrunde Gruppe A und B; deren offene Plätze nennen die Vorrunde mit Nummern
/// („1. Gruppe 1“), obwohl der gespeicherte Platzhalter „1. Gruppe A“ heißt. Die Regel selbst steht in den Unit-Tests
/// (<c>GruppenbezeichnungenTests</c>), das Szenario prüft nur die Verdrahtung der Anzeigen.</summary>
public sealed class GruppenbezeichnungTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORLAGE = "FIFA WM";
    private const string VARIANTE = "16 Teams · 1974–1978";
    private const string VORRUNDE = "Gruppenphase";
    private const string ZWISCHENRUNDE = "Zwischenrunde";

    private static readonly string[] _nationen =
    [
        "Spanien", "Frankreich", "England", "Portugal", "Belgien", "Niederlande", "Italien", "Deutschland",
        "Kroatien", "Schweiz", "Dänemark", "Österreich", "Ungarn", "Serbien", "Polen", "Schottland",
    ];

    [Fact]
    public async Task ZweiGruppenphasen_VorrundeMitNummernZwischenrundeMitBuchstaben()
    {
        string rangliste = await TestRanglisten.NationenAnlegenAsync(datenbank, _nationen);
        string name = app.Hauptfenster.TurnierAusVorlageErstellen(VORLAGE, VARIANTE);
        await TestTurniere.StandardRanglisteEntfernenAsync(datenbank, name);
        await TestTurniere.QuotenEntfernenAsync(datenbank, name);
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen(name);

        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(VORRUNDE);
        auslosung.RanglisteWaehlen(rangliste);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();

        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(VORRUNDE);
        spielplan.GruppenTabellen().Keys.Should().BeEquivalentTo(["Gruppe 1", "Gruppe 2", "Gruppe 3", "Gruppe 4"],
            "die erste von zwei Gruppenphasen nummeriert ihre Gruppen");

        spielplan.RundeWaehlen(ZWISCHENRUNDE);
        spielplan.GruppenTabellen().Keys.Should().BeEquivalentTo(["Gruppe A", "Gruppe B"],
            "die zweite Gruppenphase hat Buchstaben");
        spielplan.OffenePlaetze().Should().Contain("1. Gruppe 1", "der offene Platz nennt die Vorrunde mit ihrer Nummer")
            .And.NotContain("1. Gruppe A");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
