using System.Text.Json;
using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>#750: „Abbrechen“ in der Karte „Verbindung“ der Datenbankwartung verwirft geänderte Felder. Das geht nur
/// ohne Verbindungsvorgabe von außen (sonst sind die Felder gesperrt), die App startet hier also mit eigener
/// Einstellungsdatei. Es wird nie gespeichert: Die Testdatenbank und die Einstellungen bleiben unberührt.</summary>
public sealed class VerbindungAbbrechenTests(TestDatenbank datenbank) : IDisposable
{
    private const string HAUPTFENSTER = "Turnierverwaltung";

    private readonly string _datenpfad = Path.Combine(datenbank.LaufOrdner, $"verbindung-abbrechen-{Guid.NewGuid():N}");
    private AppSession? _sitzung;

    [Fact]
    public void Abbrechen_VerwirftGeaenderteVerbindungsfelder_UndSpeichertNichts()
    {
        _sitzung = SitzungOhneVorgabe.Starten(datenbank, _datenpfad, SitzungOhneVorgabe.Ziel(datenbank).Port);
        var fenster = _sitzung.WaitForWindow(HAUPTFENSTER, SitzungOhneVorgabe.StartZeit);
        var seite = new Hauptfenster(fenster).DatenbankwartungOeffnen();

        // Davor: Die Karte zeigt die Testdatenbank, ist bearbeitbar und hat nichts zu speichern oder zu verwerfen
        seite.Datenbank.Should().Be(datenbank.Name);
        seite.VerbindungGesperrt.Should().BeFalse("ohne Vorgabe von außen sind die Felder bearbeitbar");
        seite.VerbindungSpeichernMoeglich.Should().BeFalse();
        seite.VerbindungAbbrechenMoeglich.Should().BeFalse();
        var benutzer = seite.Benutzer;
        var einstellungenVorher = DatenbankBlock();

        seite.Benutzer = $"{benutzer}_geaendert";

        // K1
        Wait.Until(() => seite.VerbindungAbbrechenMoeglich, Wait.DefaultTimeout, "'Abbrechen' freigegeben");
        seite.VerbindungSpeichernMoeglich.Should().BeTrue();
        seite.Benutzer.Should().Be($"{benutzer}_geaendert");

        seite.VerbindungAbbrechen();

        // K2
        Wait.Until(() => !seite.VerbindungAbbrechenMoeglich, Wait.DefaultTimeout, "'Abbrechen' wieder gesperrt");
        seite.Benutzer.Should().Be(benutzer, "Abbrechen lädt den gespeicherten Wert zurück");
        seite.VerbindungSpeichernMoeglich.Should().BeFalse();

        // K3
        DatenbankBlock().Should().Be(einstellungenVorher, "Abbrechen schreibt nichts in die Einstellungsdatei");
    }

    public void Dispose()
    {
        var kontext = TestContext.Current;
        if (_sitzung is { HasExited: false } && kontext.TestState?.Result == TestResult.Failed)
        {
            var ordner = Path.Combine(datenbank.LaufOrdner, "fehlschlaege");
            Directory.CreateDirectory(ordner);
            var bild = Path.Combine(ordner, $"verbindung-abbrechen-{DateTime.Now:HHmmss-fff}.png");
            _sitzung.CaptureScreenshot(bild);
            kontext.AddAttachment("Bildschirmfoto", File.ReadAllBytes(bild), "image/png");
        }
        _sitzung?.Dispose();
    }

    /// <summary>Der Block „Datenbank“ der Einstellungsdatei als Text; andere Einstellungen können sich unabhängig davon
    /// ändern.</summary>
    private string DatenbankBlock()
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(_datenpfad, "einstellungen.json")));
        return json.RootElement.GetProperty("Datenbank").GetRawText();
    }
}
