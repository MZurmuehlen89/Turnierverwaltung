using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Die Auswertungen der Statistik sind verdrahtet (#534, gekürzt in #776): Nach einem simulierten Spieltag der
/// Vorlage „Bundesliga“ (echtes Heimrecht) zeigen „Gesamt“, „Heim“ und „Auswärts“ die Mannschaften des Spielplans, jede
/// weitere Auswertung zeigt eine Tabelle, „Turnier“ meldet den offenen Sieger und der Tabellenverlauf zeigt aktuell die
/// Tabelle des Spielplans. Die Fachregeln (Heim + Auswärts = Gesamt, Form, Tore und Zu-Null, Halbzeit, Serien, Fairplay,
/// Verbände, Tabellenstand nach Spieltag) stehen als Unit-Tests in <c>StatistikAuswertungenKonsistenzTests</c>.</summary>
public sealed class StatistikAuswertungenTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string SAISON = "Saison";
    private const int TEAMS = 18;
    private const int SPIELE_JE_SPIELTAG = TEAMS / 2;

    [Fact]
    public void Auswertungen_ZeigenDieMannschaftenDesSpielplans()
    {
        var turnier = app.Hauptfenster.TurnierAusVorlageAnlegen("Bundesliga", "18 Teams");
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(SAISON);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(SAISON);
        spielplan.SpieltagWaehlen(1);
        spielplan.Simulieren(Spielmenge.Spieltag, SPIELE_JE_SPIELTAG);
        var spiele = spielplan.SpieleJeSpieltag(1);
        var spielplanTabelle = spielplan.Tabelle();

        var statistik = turnier.Statistik();
        var gesamt = statistik.Tabelle("Gesamt");
        var heim = statistik.Tabelle("Heim");
        var auswaerts = statistik.Tabelle("Auswärts");
        string[] weitere = ["Form", "Halbzeit", "Tore und Zu-Null", "Serien", "Fairplay", "Verbände"];
        var tabellen = weitere.ToDictionary(titel => titel, statistik.Tabelle);
        statistik.AuswertungWaehlen("Turnier");
        statistik.TurnierausgangOffenAbwarten().Should().StartWith("Noch offen",
            "nach einem von 34 Spieltagen steht der Sieger nicht fest (#662)");
        statistik.AuswertungWaehlen("Tabellenverlauf");
        var verlaufAktuell = statistik.RundentabelleNach("aktueller Stand");

        spiele.Should().HaveCount(SPIELE_JE_SPIELTAG).And.OnlyContain(s => s.IstGespielt);
        var teams = spiele.SelectMany(s => new[] { s.Heim, s.Auswaerts }).ToHashSet();
        gesamt.Select(z => z.Mannschaft).Should().BeEquivalentTo(teams, "die Gesamttabelle führt alle Mannschaften des Spielplans");
        heim.Select(z => z.Mannschaft).Should().BeEquivalentTo(spiele.Select(s => s.Heim), "Heim: die Gastgeber des Spieltags");
        auswaerts.Select(z => z.Mannschaft).Should().BeEquivalentTo(spiele.Select(s => s.Auswaerts), "Auswärts: die Gäste");
        tabellen.Should().AllSatisfy(t => t.Value.Should().NotBeEmpty($"die Auswertung „{t.Key}“ zeigt eine Tabelle"));
        verlaufAktuell.Should().Equal(spielplanTabelle, "der Tabellenverlauf zeigt aktuell die Tabelle des Spielplans");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
