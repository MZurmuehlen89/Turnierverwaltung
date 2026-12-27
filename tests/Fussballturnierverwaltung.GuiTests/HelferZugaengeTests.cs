using FlaUI.Core.AutomationElements;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Seite „Helfer-Zugänge“ in WinUI (#658 K1): Verdrahtung von Turnierauswahl, Formular, Code und Sperren. Die
/// Logik prüfen die ViewModel-Tests. Die PIN steht in keiner Testmeldung (K11).</summary>
public sealed class HelferZugaengeTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void Anlegen_CodeZeigen_UndSperren()
    {
        string turnier = $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
        app.Aufbau.TurnierVonHand(turnier, 4, HandTurnier.REGELWERK, [new("Liga", Rundenart.Liga, 4, 2, null)], []);
        var seite = new HelferZugaengeSeite(app.Hauptfenster.HelferZugaengeOeffnen(), app.Hauptfenster);

        seite.TurnierWaehlen(turnier);
        seite.Anlegen("Feld 1 – Anna");

        seite.Eintraege.Should().ContainSingle().Which.Should().Be("Feld 1 – Anna");
        seite.CodeZeigen();
        (seite.Pin.Length == 8).Should().BeTrue("die PIN hat acht Ziffern");
        seite.QrCodeSichtbar.Should().BeFalse("ohne eingeschalteten Web-Zugang gibt es keine Adresse");
        seite.Hinweis.Should().Contain("Web-Zugang");

        seite.Sperren();
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }
}
