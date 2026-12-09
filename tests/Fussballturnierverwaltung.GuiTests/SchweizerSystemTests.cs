using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Rundenart „Schweizer System“ (#561): ein von Hand aufgebautes Turnier mit einer Runde aus 8 Teams und
/// 3 Spieltagen, Spieltag für Spieltag simuliert und generiert. Eigene Klasse und damit eigene App-Sitzung, siehe
/// <see cref="HandTurnier"/>. Geprüft werden Invarianten, keine festen Werte.</summary>
public sealed class SchweizerSystemTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string RUNDE = "Schweizer System";
    private const int TEAMS = 8;
    private const int SPIELTAGE = 3;
    private const int SPIELE_JE_SPIELTAG = TEAMS / 2;

    // Die Fachinvarianten (kein Paar zweimal, Tabellenführer trifft den bestplatzierten neuen Gegner) prüft
    // SchweizerSpieltageTests als Unit-Test (#773); hier die Verdrahtung: Spieltag simulieren, nächsten generieren.
    [Fact]
    public void Spieltag_SimulierenUndNaechstenGenerieren_ZeigtFortschrittUndNeueSpiele()
    {
        var turnier = TurnierAufbauenUndAuslosen();
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(RUNDE);
        spielplan.SchweizerFortschritt.Should().Be($"Spieltag 1 von {SPIELTAGE}");
        spielplan.RundeSimulieren(SPIELE_JE_SPIELTAG);

        spielplan.NaechstenSpieltagGenerieren();

        spielplan.SchweizerFortschritt.Should().Be($"Spieltag 2 von {SPIELTAGE}");
        spielplan.Fortschritt.Should().Be((SPIELE_JE_SPIELTAG, 2 * SPIELE_JE_SPIELTAG));
        var spiele = spielplan.SpieleJeSpieltag(2);
        spiele.Should().HaveCount(2 * SPIELE_JE_SPIELTAG);
        spiele.Count(s => s.IstGespielt).Should().Be(SPIELE_JE_SPIELTAG, "Spieltag 1 ist gespielt, Spieltag 2 offen");
    }

    // #627: die Ziehung von Hand paart wie die automatische Auslosung (Team, dann Gegner) – die Paarungen sind die
    // Spiele des ersten Spieltags.
    [Fact]
    public void HandZiehung_PaartTeamUndGegner_ErgibtSpieltagEins()
    {
        var (turnier, auslosung) = TurnierAufbauen("Manuell");

        auslosung.HandZiehungStarten();
        auslosung.HandEinenSchrittZiehen();
        auslosung.HandAnsage.Should().Contain("ziehe den Gegner", "das Schweizer System zieht Paarungen");
        auslosung.HandZiehungDurchspielen();
        auslosung.HandFortschritt.Should().Be($"{TEAMS} von {TEAMS} Teams gezogen");
        auslosung.HandZiehungAbschliessen();

        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(RUNDE);
        spielplan.SchweizerFortschritt.Should().Be($"Spieltag 1 von {SPIELTAGE}");
        var spiele = spielplan.Spiele(); // nur Spieltag 1 generiert, ohne Spieltag-Auswahl
        spiele.Should().HaveCount(SPIELE_JE_SPIELTAG);
        var teams = spiele.SelectMany(s => new[] { s.Heim, s.Auswaerts }).ToHashSet();
        teams.Should().HaveCount(TEAMS);
        SpielplanInvarianten.JedesTeamEinmalJeSpieltag(spiele, teams, 1);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private TurnierdurchfuehrungSeite TurnierAufbauenUndAuslosen()
    {
        var (turnier, auslosung) = TurnierAufbauen();
        auslosung.Durchfuehren();
        return turnier;
    }

    private (TurnierdurchfuehrungSeite Turnier, AuslosungReiter Auslosung) TurnierAufbauen(string? auslosungsart = null)
    {
        string name = HandTurnier.EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, HandTurnier.REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(RUNDE, "Schweizer System", TEAMS, 1);
        runden.SpieltageSetzen(SPIELTAGE);
        runden.Speichern();

        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen();
        turnier.GewaehltesTurnier.Should().Be(name);
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(RUNDE, auslosungsart);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        return (turnier, auslosung);
    }
}
