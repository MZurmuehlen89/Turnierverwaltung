using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>DFB-Pokal mit Profi- und Amateurtopf (#470), an der Vorlage mit den Seed-Vereinen und der Ligapyramide.
/// Heimrecht des Amateurtopfs und die 2. Runde nach Spielklasse prüft <c>VorlagenAuslosungTests</c> als Unit-Test (#774);
/// hier nur die Verdrahtung: 1. Runde auslosen, 32 Spiele im Spielplan.</summary>
public sealed class DfbPokalTests(TurnierverwaltungApp app)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string ERSTE_RUNDE = "1. Runde";

    [Fact]
    public void Pokal_ErsteRunde_WirdAusgelostUndImSpielplanSichtbar()
    {
        string name = app.Hauptfenster.TurnierAusVorlageErstellen("DFB-Pokal", "64 Teams");
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen(name);

        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(ERSTE_RUNDE);
        auslosung.WarteBisAlleZugewiesen();
        auslosung.Durchfuehren();

        turnier.SpieleDerRunde(ERSTE_RUNDE).Should().HaveCount(32);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
