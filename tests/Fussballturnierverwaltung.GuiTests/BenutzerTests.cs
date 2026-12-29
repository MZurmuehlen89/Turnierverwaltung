using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Seite „Benutzer“ und Reiter „Turnierteam“ in WinUI (#847 K3): Verdrahtung von Formular, Code, Zuordnung an
/// beiden Stellen und Deaktivieren samt Eintrag im Anmeldeprotokoll (#846). Die Logik prüfen die ViewModel-Tests. Die PIN steht in keiner Testmeldung (K11).</summary>
public sealed class BenutzerTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void Anlegen_Zuordnen_ImTurnierteamSehen_UndDeaktivieren()
    {
        string turnier = $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
        app.Aufbau.TurnierVonHand(turnier, 4, HandTurnier.REGELWERK, [new("Liga", Rundenart.Liga, 4, 2, null)], []);
        string name = $"Anna {Guid.NewGuid().ToString("N")[..6]}";
        var seite = new BenutzerSeite(app.Hauptfenster.BenutzerOeffnen(), app.Hauptfenster);

        seite.Anlegen(name);
        seite.CodeZeigen();
        (seite.Pin.Length == 8).Should().BeTrue("die PIN hat acht Ziffern");
        seite.QrCodeSichtbar.Should().BeFalse("ohne eingeschalteten Web-Zugang gibt es keine Adresse");
        seite.Hinweis.Should().Contain("Web-Zugang");
        seite.ZuTurnierHinzufuegen(turnier);

        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(turnier);
        turniere.Turnierteam().Should().ContainSingle(m => m.StartsWith(name));

        seite = new BenutzerSeite(app.Hauptfenster.BenutzerOeffnen(), app.Hauptfenster);
        seite.Auswaehlen(name);
        seite.Turniere.Should().ContainSingle(t => t.StartsWith(turnier));
        seite.Deaktivieren(name);
        app.Hauptfenster.AnmeldeprotokollTitel().Should().Contain(t => t.StartsWith($"Zugang deaktiviert · {name}"));
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }
}
