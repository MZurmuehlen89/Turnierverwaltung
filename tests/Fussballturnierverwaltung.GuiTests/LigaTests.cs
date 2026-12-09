using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Rundenart „Liga“ mit Hin- und Rückrunde (#560), an der Vorlage „Bundesliga“: 18 Teams aus der
/// Ligapyramide. Die Fachinvarianten der Saison (jedes Paar hin und zurück, ein Spiel je Team und Spieltag,
/// Heimrecht im Wechsel, stimmige Tabelle) prüft <c>LigaSaisonTests</c> als Unit-Test (#773); hier bleibt die
/// Verdrahtung: Auslosung durchführen, Spielplan zeigt alle Spiele.</summary>
public sealed class LigaTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORLAGE = "Bundesliga";
    private const string VARIANTE = "18 Teams";
    private const string SAISON = "Saison";

    private const int TEAMS = 18;
    private const int SPIELE = TEAMS * (TEAMS - 1);

    [Fact]
    public void Saison_ZeigtAlleSpieleDesSpielplans_AuchBeiWiederholtemLesen()
    {
        var turnier = app.Hauptfenster.TurnierAusVorlageAnlegen(VORLAGE, VARIANTE);
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(SAISON);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();

        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(SAISON);
        // Alle 306 Zeilen auf einmal, zweimal hintereinander: Ohne Pause zwischen den Realize-Aufrufen lieferte
        // ReadAllItems hier veraltete Zeilen (#569)
        var alle = spielplan.Spiele();
        alle.Should().HaveCount(SPIELE).And.OnlyContain(s => !s.IstGespielt);
        spielplan.Spiele().Should().Equal(alle, "ein zweites Lesen liefert dasselbe");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
