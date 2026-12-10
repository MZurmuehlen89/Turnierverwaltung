using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Import und Export über die Windows-Dateidialoge (#537, gekürzt in #776): Eine eigene Mannschaft wird
/// exportiert und die Datei wieder importiert — beide Dialoge laufen, die Meldungen zeigen Pfad und Ergebnis, die
/// Mannschaft bleibt unverändert in der Liste. Dass eine gelöschte Mannschaft aus der Datei mit denselben Werten
/// wiederkommt, prüft <c>MannschaftenCsvTests</c> als Unit-Test. Die Datei liegt im Temp-Ordner unter eindeutigem
/// Namen und wird am Ende gelöscht.</summary>
public sealed class ImportExportTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private readonly string _datei = Path.Combine(Path.GetTempPath(), $"GuiTest_{Guid.NewGuid():N}.csv");

    [Fact]
    public void Mannschaften_ExportUndImport_ZeigenPfadUndErgebnisUndLassenDieMannschaftUnveraendert()
    {
        string name = $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
        var mannschaften = app.Hauptfenster.MannschaftenOeffnen();
        mannschaften.Anlegen(name, "GTI", 70);
        var original = mannschaften.Eintrag(name);

        var importExport = app.Hauptfenster.ImportExportOeffnen();
        importExport.MannschaftenExportieren(_datei);
        importExport.Fehlermeldung.Should().BeEmpty();
        importExport.Status.Should().Contain(_datei, "exportiert wird an den im Dialog eingegebenen Pfad");
        File.ReadAllText(_datei).Should().Contain(name, "die Datei enthält die neue Mannschaft");

        importExport = app.Hauptfenster.ImportExportOeffnen();
        importExport.MannschaftenImportieren(_datei).Should().Contain("aktualisiert").And.NotContain("neu",
            "alle exportierten Mannschaften sind schon vorhanden");
        importExport.Fehlermeldung.Should().BeEmpty();

        app.Hauptfenster.MannschaftenOeffnen().Eintrag(name).Should().Be(original);
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        File.Delete(_datei);
    }
}
