using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Ohne eigene Eingabe fragt kein Listenwechsel nach ungespeicherten Änderungen (#812 K3): Schriebe eine ComboBox
/// beim Füllen des Formulars einen Wert zurück, erschiene seit #812 eine grundlose Rückfrage. Liest nur den Seed.</summary>
public sealed class ListenwechselTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Theory]
    [InlineData("Mannschaften")]
    [InlineData("Länder")]
    [InlineData("Verbände")]
    [InlineData("Ranglisten")]
    [InlineData("Regelwerke")]
    public void WechselOhneEingabe_FragtNicht(string seite)
    {
        var editor = Oeffnen(seite);
        var namen = editor.ErsteEintraege(2);
        namen.Should().HaveCount(2);

        foreach (string name in (string[])[namen[0], namen[1], namen[0]])
        {
            editor.Anklicken(name);
            editor.FormularAbwarten(name);
            app.Hauptfenster.OffeneDialoge.Should().BeEmpty();
        }
        editor.SpeichernFreigegeben.Should().BeFalse("nichts ist geändert");
    }

    private StammdatenEditor Oeffnen(string seite) => seite switch
    {
        "Mannschaften" => app.Hauptfenster.MannschaftenOeffnen().Editor,
        "Länder" => app.Hauptfenster.LaenderUndVerbaendeOeffnen().LaenderReiter(),
        "Verbände" => app.Hauptfenster.LaenderUndVerbaendeOeffnen().VerbaendeReiter(),
        "Ranglisten" => app.Hauptfenster.RanglistenOeffnen().Editor,
        _ => app.Hauptfenster.RegelwerkeOeffnen().Editor,
    };

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }
}
