using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Die Verband-Filter der freien Einzelspiel-Simulation (#747). Eigene Klasse, damit die Seite wirklich zum
/// ersten Mal geöffnet wird.</summary>
public sealed class EinzelspielVerbandFilterTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string ALLE = "— Alle —";

    /// <summary>K1 + K2: Beide Filter zeigen „— Alle —“, beim ersten und bei jedem weiteren Öffnen (die Seite beginnt dann
    /// neu); ein gewählter Verband grenzt die Mannschaften ein.</summary>
    [Fact]
    public void VerbandFilter_IstNachDemOeffnenNieLeer()
    {
        var seite = app.Hauptfenster.EinzelspielSimulationOeffnen();
        (seite.HeimVerband, seite.AuswaertsVerband).Should().Be((ALLE, ALLE), "erstes Öffnen");

        seite.HeimVerbandWaehlen("UEFA");
        seite.HeimVerbandAbwarten("UEFA").Should().Be("UEFA");
        seite.HeimBietet("Deutschland").Should().BeTrue();
        seite.HeimBietet("Brasilien").Should().BeFalse("der Filter gilt");

        seite = app.Hauptfenster.EinzelspielSimulationOeffnen();
        (seite.HeimVerband, seite.AuswaertsVerband).Should().Be((ALLE, ALLE), "gleicher Menüeintrag erneut");

        app.Hauptfenster.MannschaftenOeffnen();
        seite = app.Hauptfenster.EinzelspielSimulationOeffnen();
        (seite.HeimVerband, seite.AuswaertsVerband).Should().Be((ALLE, ALLE), "weg und zurück");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
