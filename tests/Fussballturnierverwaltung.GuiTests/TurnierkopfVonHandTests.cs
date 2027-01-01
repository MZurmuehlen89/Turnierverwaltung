using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Turnierkopf ohne Vorlage (#531): anlegen und bearbeiten mit Live-Prüfung, Löschen mit Rückfrage. Jeder
/// Test legt sein Turnier unter eindeutigem Namen selbst an; der Seed bleibt unverändert. Warum die Szenarien aus
/// #531 auf vier Klassen verteilt sind, steht bei <see cref="HandTurnier"/>.</summary>
public sealed class TurnierkopfVonHandTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string NAME_LEER = "Turniername darf nicht leer sein.";
    private const string SAISON_LEER = "Saison/Jahr darf nicht leer sein.";
    private const string ENDE_VOR_START = "Endjahr darf nicht vor dem Startjahr liegen.";

    /// <summary>Ein neues, leeres Formular meldet seine Pflichtfelder in der Meldungsleiste. Gespeicherte Änderungen —
    /// Basisdaten, Variante und der Schalter „Dynamische Teamstärke“ (#359, K8) — stehen nach dem erneuten Öffnen der Seite
    /// noch da. Welche Meldungen wann entstehen und wann Speichern gesperrt ist, prüft <c>TurnierkopfViewModelTests</c>
    /// (#782); ebenso, dass der Schalter ausgeschaltet startet und das Formular ungespeichert macht.</summary>
    [Fact]
    public void Turnierkopf_MeldetPflichtfelder_UndSpeichertAenderungenInklusiveSchalter()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        var kopf = turniere.Kopf();
        kopf.Neu();
        turniere.KopfFehlerAbwarten(NAME_LEER, SAISON_LEER).Should().BeEquivalentTo(NAME_LEER, SAISON_LEER);

        string name = EindeutigerName();
        kopf.WertSetzen("Name", name);
        kopf.WertSetzen("Saison", "2027");
        kopf.WertSetzen("Mannschaftsanzahl", "8");
        turniere.KopfFehlerAbwarten().Should().BeEmpty();
        kopf.Speichern();

        kopf.WertSetzen("Variante", "von Hand");
        kopf.SchalterSetzen("DynamischeTeamstaerke", true);
        kopf.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        kopf = app.Hauptfenster.TurniereOeffnen().Kopf();
        kopf.Auswaehlen(name);
        (kopf.Wert("Saison"), kopf.Wert("Mannschaftsanzahl"), kopf.Wert("Variante"), kopf.Schalter("DynamischeTeamstaerke"))
            .Should().Be(("2027", "8", "von Hand", true));
    }

    /// <summary>Feldmarkierung (#595): Die Pflichtfelder tragen ihren Fehler (HelpText); „Endjahr vor Startjahr“
    /// markiert nur das Endjahr, und ein Klick auf den Fehler in der Meldungsleiste setzt den Fokus dorthin.</summary>
    [Fact]
    public void Feldmarkierung_ZeigtDenFehlerAmFeld_UndDieLeisteSpringtHin()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        var kopf = turniere.Kopf();
        kopf.Neu();
        Feldmarkierung.FehlerAbwarten(kopf.Feld("Name"), NAME_LEER).Should().Be(NAME_LEER);
        Feldmarkierung.FehlerAbwarten(kopf.Feld("Saison"), SAISON_LEER).Should().Be(SAISON_LEER);

        kopf.WertSetzen("Name", EindeutigerName());
        kopf.WertSetzen("Saison", "2027");
        kopf.WertSetzen("Startjahr", "2027");
        kopf.WertSetzen("Endjahr", "2026");
        turniere.KopfFehlerAbwarten(ENDE_VOR_START).Should().Equal(ENDE_VOR_START);
        Feldmarkierung.FehlerAbwarten(kopf.Feld("Endjahr"), ENDE_VOR_START).Should().Be(ENDE_VOR_START);
        Feldmarkierung.FehlerAbwarten(kopf.Feld("Startjahr"), "").Should().BeEmpty("markiert wird nur das Endjahr");
        Feldmarkierung.FehlerAbwarten(kopf.Feld("Name"), "").Should().BeEmpty();

        kopf.Meldungen.Anspringen(ENDE_VOR_START);
        Feldmarkierung.FokusAbwarten(kopf.Feld("Endjahr")).Should().BeTrue("der Klick springt ins Feld des Fehlers");

        kopf.Abbrechen();
    }

    /// <summary>Titelverteidiger als Mehrfachauswahl (#577, #731): zwei hinzufügen, einen mit ✕ wieder entfernen, speichern;
    /// nach erneutem Öffnen steht nur der andere da. Was die Liste wählt und in der Kopfzeile nennt, prüft
    /// <c>TitelGastgeberViewModelTests</c> (#782).</summary>
    [Fact]
    public void Titelverteidiger_HinzufuegenEntfernenUndSpeichern()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        var titelverteidiger = turniere.Titelverteidiger();
        titelverteidiger.Aufklappen();
        titelverteidiger.Hinzufuegen("Spanien");
        titelverteidiger.Hinzufuegen("Frankreich");
        titelverteidiger.Entfernen(titelverteidiger.Gewaehlte().ToList().IndexOf("Spanien"));
        turniere.Kopf().Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        titelverteidiger = turniere.Titelverteidiger();
        titelverteidiger.Aufklappen();
        titelverteidiger.Gewaehlte().Should().Equal("Frankreich");
    }

    [Fact]
    public void Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        var kopf = turniere.Kopf();

        kopf.Loeschen(bestaetigen: false);
        kopf.Eintrag(name, e => e).Should().NotBeNull("Abbrechen lässt das Turnier stehen");

        kopf.Auswaehlen(name);
        kopf.Loeschen(bestaetigen: true);
        kopf.NichtMehrGelistetAbwarten(name).Should().BeTrue("das Turnier ist gelöscht");
    }

    /// <summary>Gruppierte Liste (#551 K8), nur die Verdrahtung: Klick auf den Gruppenkopf, Pfeil rechts und die Auswahl
    /// einer Vorlage unter ihrem Wettbewerb. Reihenfolge, Zustand und Suche prüfen die ViewModel-Tests.</summary>
    [Fact]
    public void Turnierliste_KlapptGruppenPerKlickUndPfeiltaste()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        var liste = turniere.Liste();
        liste.VorlagenAnzeigen();

        liste.Anklicken("Weltmeisterschaft");
        liste.Abwarten("FIFA WM", vorhanden: false).Should().BeTrue("die Kategorie ist zugeklappt");

        Keyboard.Press(VirtualKeyShort.RIGHT);
        liste.Abwarten("FIFA WM", vorhanden: true).Should().BeTrue("Pfeil rechts klappt auf");

        liste.Anklicken("FIFA WM");
        liste.ErsteUnterAnklicken("FIFA WM");
        turniere.Kopf().FormularAbwarten("FIFA WM");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
