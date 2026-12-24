using FluentAssertions;
using FluentAssertions.Execution;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Die Filter der Stammdatenseiten zeigen beim Öffnen „— Alle —“ (#838).</summary>
public sealed class FilterAnzeigeTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string ALLE = "— Alle —";

    /// <summary>K1 + K2: beim ersten und beim erneuten Öffnen.</summary>
    [Fact]
    public void Filter_SindNachDemOeffnenNieLeer()
    {
        using var alle = new AssertionScope(); // jede Seite melden, nicht nur die erste leere
        for (var oeffnen = 1; oeffnen <= 2; oeffnen++)
        {
            var mannschaften = app.Hauptfenster.MannschaftenOeffnen();
            (mannschaften.LandFilter, mannschaften.VerbandFilter).Should().Be((ALLE, ALLE), "Mannschaften, Öffnen {0}", oeffnen);

            app.Hauptfenster.LaenderUndVerbaendeOeffnen().LaenderVerbandFilter.Should()
                .Be(ALLE, "Länder, Öffnen {0}", oeffnen);
        }

        var ranglisten = app.Hauptfenster.RanglistenOeffnen();
        ranglisten.Editor.Neu();
        ranglisten.VerbandFilter.Should().Be(ALLE, "Ranglisten");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
