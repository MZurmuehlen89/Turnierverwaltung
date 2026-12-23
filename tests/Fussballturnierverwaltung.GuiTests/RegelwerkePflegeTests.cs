using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Stammdatenpflege Regelwerke (#530): anlegen, bearbeiten, Live-Prüfung des Punktesystems (#602) und
/// Löschen mit Rückfrage. Jeder Test legt sein Regelwerk unter eindeutigem Namen selbst an; der Seed bleibt
/// unverändert. Die Hinweistexte aller Regelsets und das Löschen ohne Bestätigung prüft auch
/// <c>RegelwerkeViewModelTests</c> (#782).</summary>
public sealed class RegelwerkePflegeTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private readonly RegelwerkeSeite _seite = app.Hauptfenster.RegelwerkeOeffnen();

    [Fact]
    public void Anlegen_SpeichertDasPunktesystem()
    {
        string name = EindeutigerName();

        _seite.Anlegen(name, new Punkte(2, 1, 0));

        _seite.Gelistet(name).Should().Be(name);
        _seite.Editor.Auswaehlen(name);
        _seite.Punkte.Should().Be(new Punkte(2, 1, 0));
    }

    [Fact]
    public void Bearbeiten_UebernimmtDieAenderungen()
    {
        string name = EindeutigerName();
        _seite.Anlegen(name, new Punkte(2, 1, 0));

        _seite.Editor.Auswaehlen(name);
        _seite.Editor.WertSetzen("GueltigVon", "1994");
        _seite.Editor.WertSetzen("GueltigBis", "2005");
        _seite.PunkteSetzen(new Punkte(3, 1, 0));
        _seite.Editor.Speichern();

        // Nach dem Speichern lädt die Seite neu; das Formular zeigt dann die Werte aus der Datenbank
        _seite.Editor.Auswaehlen(name);
        _seite.Editor.Wert("GueltigVon").Should().Be("1994");
        _seite.Editor.Wert("GueltigBis").Should().Be("2005", "Gültig bis (#662) bleibt nach dem Neuladen stehen");
        _seite.Punkte.Should().Be(new Punkte(3, 1, 0));
    }

    /// <summary>Ein Sieg muss mehr Punkte bringen als ein Unentschieden: die Live-Prüfung markiert den Sieg-Regler und
    /// sperrt Speichern; die Leiste springt in den Regler, ein gültiger Wert gibt Speichern wieder frei (#602).</summary>
    [Fact]
    public void SiegNichtMehrWertAlsUnentschieden_SperrtSpeichernUndMarkiertDenSieg()
    {
        const string MELDUNG = "Punkte für Sieg (1) müssen größer als für Unentschieden (1) sein – sonst gibt es keinen Anreiz zu gewinnen.";
        _seite.Editor.Neu();
        _seite.Editor.WertSetzen("Name", EindeutigerName());
        _seite.PunkteSetzen(new Punkte(1, 1, 0));

        Feldmarkierung.FehlerAbwarten(_seite.Editor.Feld("PunkteSieg"), MELDUNG).Should().Be(MELDUNG);
        Feldmarkierung.FehlerAbwarten(_seite.Editor.Feld("PunkteUnentschieden"), "").Should().BeEmpty();
        _seite.Editor.SpeichernFreigabeAbwarten(false).Should().BeFalse("die Prüfung meldet einen Fehler");
        _seite.Editor.Meldungen.Anspringen(MELDUNG);
        Feldmarkierung.FokusAbwarten(_seite.Editor.Feld("PunkteSieg")).Should().BeTrue("der Klick springt in den Regler");

        _seite.PunkteSetzen(new Punkte(3, 1, 0));
        Feldmarkierung.FehlerAbwarten(_seite.Editor.Feld("PunkteSieg"), "").Should().BeEmpty();
        _seite.Editor.SpeichernFreigabeAbwarten(true).Should().BeTrue();

        // Hinweis zum direkten Vergleich (#628): er folgt dem gewählten Regelset
        _seite.RegelsetWaehlen("UEFA Standard", "neu gerechnet").Should().Contain("Mini-Tabelle");

        _seite.Editor.Abbrechen();
    }

    [Fact]
    public void Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        string name = EindeutigerName();
        _seite.Anlegen(name, new Punkte(3, 1, 0));

        _seite.Editor.Auswaehlen(name);
        _seite.Editor.Loeschen(bestaetigen: false);
        _seite.Gelistet(name).Should().Be(name, "Abbrechen lässt das Regelwerk stehen");

        _seite.Editor.Auswaehlen(name);
        _seite.Editor.Loeschen(bestaetigen: true);
        _seite.Editor.NichtMehrGelistetAbwarten(name).Should().BeTrue("das Regelwerk ist gelöscht");
    }

    /// <summary>Listenwechsel und Suche verwerfen ungespeicherte Änderungen nicht (#812): Nach „Abbrechen“ steht die
    /// Auswahl wieder auf dem alten Eintrag, und auch ausgeblendet lässt er sich speichern. Die Antworten „Speichern“ und
    /// „Verwerfen“ prüft <c>RegelwerkeViewModelTests</c>.</summary>
    [Fact]
    public void ListenwechselMitAenderungen_FragtUndSpringtZurueck()
    {
        string stamm = EindeutigerName();
        string alt = $"{stamm} A", andere = $"{stamm} B", neu = $"{stamm} C";
        _seite.Anlegen(alt, new Punkte(3, 1, 0));
        _seite.Anlegen(andere, new Punkte(3, 1, 0));
        _seite.Editor.Suchen(stamm);

        _seite.Editor.Anklicken(alt);
        _seite.Editor.FormularAbwarten(alt);
        app.Hauptfenster.OffeneDialoge.Should().BeEmpty("ohne Änderungen fragt ein Wechsel nicht");

        _seite.Editor.WertSetzen("Name", neu);
        _seite.Editor.Anklicken(andere);
        app.Hauptfenster.UngespeichertAbbrechen();

        _seite.Editor.GewaehltAbwarten(alt).Should().Be(alt, "die Auswahl springt zurück");
        _seite.Editor.Wert("Name").Should().Be(neu);

        _seite.Editor.Suchen(andere);
        _seite.Editor.Wert("Name").Should().Be(neu, "die Suche blendet den Eintrag nur aus");
        _seite.Editor.Speichern();

        _seite.Gelistet(neu).Should().Be(neu);
        _seite.Gelistet(andere).Should().Be(andere);
    }

    // Ein abgebrochener Test lässt sonst ein ungespeichertes Formular offen, und die Rückfrage beim nächsten
    // Seitenwechsel hält jeden folgenden Test der Klasse auf (Gegenprobe #602).
    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }

    private static string EindeutigerName() => $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
}
