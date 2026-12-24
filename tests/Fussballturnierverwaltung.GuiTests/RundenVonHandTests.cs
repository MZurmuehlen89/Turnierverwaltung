using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Runden eines Turniers ohne Vorlage pflegen (#531). Eigene Klasse und damit eigene App-Sitzung, siehe
/// <see cref="HandTurnier"/>.</summary>
public sealed class RundenVonHandTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string GERING = "gering – es wird offen gespielt";

    /// <summary>Runden anlegen, umbenennen und entfernen; die Live-Prüfung zeigt ihre Meldung (die Sperre des Speicherns
    /// prüft <c>RundenViewModelTests</c>, #782). Nach dem Speichern und erneuten Öffnen stehen genau die gespeicherten
    /// Runden da.</summary>
    [Fact]
    public void Runden_AnlegenUmbenennenEntfernenUndSpeichern()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);

        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen("Zwischenrunde", "Liga", 4, 2);
        runden.Anlegen(FINALE, "Finale", 2, 1);

        runden.Auswaehlen(GRUPPENPHASE);
        runden.AusgangSetzen(TEAMS);
        runden.FehlerAbwarten("müssen kleiner als Eingangsteams")
            .Should().Contain(f => f.Contains("müssen kleiner als Eingangsteams", StringComparison.Ordinal));
        runden.AusgangSetzen(4);
        runden.KeineFehlerAbwarten().Should().BeEmpty();

        runden.Auswaehlen("Zwischenrunde");
        runden.Ausfuellen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.Anlegen("Überzählig", "Liga", 2, 1);
        runden.Entfernen("Überzählig");
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        wieder.Runden().Rundennamen.Should().Equal(GRUPPENPHASE, HALBFINALE, FINALE);
    }

    /// <summary>Fehler einer Runde (#601): das Feld ist markiert, die Rundenliste zählt die Fehler, und ein Klick in der
    /// Meldungsleiste wählt die Runde – beim Feldfehler fokussiert er das Feld, bei der Rundenkette nur die Runde. Welche
    /// Felder und Runden betroffen sind, prüft <c>RundenViewModelTests</c> (#782).</summary>
    [Fact]
    public void Rundenfehler_MarkiertFeldUndListe_DieLeisteWaehltDieRunde()
    {
        const string UNGERADE = "Runde 'Halbfinale': K.-o.-Rundenarten benötigen eine gerade Eingangsmannschaftsanzahl (war: 5).";
        const string KETTE = "Runde 2 ('Halbfinale') erwartet 5 Mannschaften, Runde 1 ('Gruppenphase') liefert aber 4.";
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.Anlegen(FINALE, "Finale", 2, 1);

        runden.Auswaehlen(HALBFINALE);
        runden.Ausfuellen(HALBFINALE, "K.o.-Runde", 5, 2);
        Feldmarkierung.FehlerAbwarten(runden.Feld("Eingang"), UNGERADE).Should().Be(UNGERADE);
        runden.FehlerAnzahlAbwarten(HALBFINALE, "2").Should().Be("2", "ungerader Eingang und die Rundenkette");

        runden.Auswaehlen(FINALE);
        runden.Meldungen.Anspringen(UNGERADE);
        runden.GezeigteRundeAbwarten(HALBFINALE).Should().Be(HALBFINALE);
        Feldmarkierung.FokusAbwarten(runden.Feld("Eingang")).Should().BeTrue("der Klick springt ins Feld");

        runden.Auswaehlen(FINALE);
        runden.Meldungen.Anspringen(KETTE);
        runden.GezeigteRundeAbwarten(HALBFINALE).Should().Be(HALBFINALE, "die Rundenkette zeigt die Runde");
        runden.Abbrechen(); // sonst fragt die App im nächsten Test nach den ungespeicherten Runden (#820)
    }

    /// <summary>Fehler in einer Übergangsregel (#601): die Zeile ist markiert; ein Klick in der Leiste wählt die
    /// Quellrunde, öffnet die Regel und springt in die Zeile. Dass nur diese Zeile markiert ist und die Quellrunde zwei
    /// Fehler zählt, prüft <c>RundenViewModelTests</c> (#782).</summary>
    [Fact]
    public void Regelfehler_DieLeisteOeffnetDieRegelUndSpringtInDieZeile()
    {
        const string ZU_GROSS = "Platzierung 5 übersteigt die Gruppengröße (4) der Quellrunde 'Gruppenphase'.";
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);

        runden.Auswaehlen(GRUPPENPHASE);
        runden.AusgehendeRegelOeffnen(HALBFINALE);
        runden.RegelPlatzBisSetzen(0, 5);
        Feldmarkierung.FehlerAbwarten(runden.RegelFeld("PlatzBis", 0), ZU_GROSS).Should().Be(ZU_GROSS);
        // Die Zählung ist die Wartebedingung: erst wenn die Rundenliste beide Fehler zeigt, ist die Prüfung durch (#782)
        runden.FehlerAnzahlAbwarten(GRUPPENPHASE, "2").Should().Be("2", "die Zeile und die ausgehende Summe");

        runden.RegelSchliessen();
        runden.Auswaehlen(HALBFINALE);
        runden.Meldungen.Anspringen(ZU_GROSS);
        runden.GezeigteRundeAbwarten(GRUPPENPHASE).Should().Be(GRUPPENPHASE);
        runden.RegelformularOffenAbwarten().Should().BeTrue("der Klick öffnet die Regel");
        Feldmarkierung.FokusAbwarten(runden.RegelFeld("PlatzBis", 0)).Should().BeTrue("und springt in die Zeile");
        runden.Abbrechen(); // wie oben (#820)
    }

    /// <summary>Tabellenbereich und „Ein Gegner je Topf“ (#662, K5): nach Speichern und erneutem Öffnen unverändert.</summary>
    [Fact]
    public void TopfLiga_BereichUndEinGegnerJeTopf_BleibenNachDemSpeichernErhalten()
    {
        const string LIGAPHASE = "Ligaphase";
        const string BEZEICHNUNG = "Champions League";
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", 36, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(LIGAPHASE, "Topf-Liga (Swiss-Modell)", 36, 24);
        runden.EinGegnerJeTopf.Should().BeFalse("davor: nicht angehakt");
        runden.EinGegnerJeTopfAnhaken();
        runden.BereichAnlegen(1, 8, BEZEICHNUNG);
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        var gespeichert = wieder.Runden();
        gespeichert.Auswaehlen(LIGAPHASE);
        gespeichert.Bereiche(1).Should().Equal([("1", "8", BEZEICHNUNG)]);
        gespeichert.EinGegnerJeTopf.Should().BeTrue("von Hand angehakt und gespeichert");
    }

    /// <summary>Übergangsregel mit Platzbereich (#662, K5): „Platz von“ und „bis“ einer Gruppenregel bleiben nach dem
    /// Speichern und erneutem Öffnen stehen; ebenso eine von Hand gewählte Spielbedeutung (#668, K7) des Halbfinales –
    /// ihre Vorbelegung je Rundenart prüft <c>RundenViewModelTests</c> (#782).</summary>
    [Fact]
    public void Uebergangsregel_PlatzVonUndBis_BleibenNachDemSpeichernErhalten()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.SpielbedeutungWaehlen(GERING);
        runden.SpielbedeutungAbwarten(GERING).Should().Be(GERING, "von Hand gewählt");
        runden.Auswaehlen(GRUPPENPHASE);
        runden.AusgehendeRegelOeffnen(HALBFINALE);
        runden.RegelPlaetze(2).Should().Equal([("1", "2"), ("1", "2")], "davor: je Gruppe die Plätze 1–2");
        // Je Gruppe weiter die Plätze 2–3: zwei Teams je Gruppe wie vorher, nur andere Plätze
        for (int zeile = 0; zeile < 2; zeile++)
        {
            runden.RegelPlatzBisSetzen(zeile, 3);
            runden.RegelPlatzVonSetzen(zeile, 2);
        }
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.RegelSchliessen();
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        var gespeichert = wieder.Runden();
        gespeichert.Auswaehlen(GRUPPENPHASE);
        gespeichert.AusgehendeRegelWaehlen();
        gespeichert.RegelPlaetze(2).Should().Equal([("2", "3"), ("2", "3")]);
        gespeichert.Auswaehlen(HALBFINALE);
        gespeichert.SpielbedeutungAbwarten(GERING).Should().Be(GERING, "gespeichert");
    }

    /// <summary>Ungespeicherte Runde (#820) mit der echten ListView, die ihre Auswahl beim Neuladen und beim Filtern leert:
    /// Speichern im Turnierkopf lässt die Runde stehen, die Wahl eines anderen Turniers fragt nach. Die übrigen Anlässe und
    /// Antworten prüft <c>TurnierlisteViewModelTests</c>.</summary>
    [Fact]
    public void UngespeicherteRunde_BleibtBeimSpeichernDesKopfs_TurnierwechselFragt()
    {
        string anderes = EindeutigerName(), name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(anderes, "2027", TEAMS, REGELWERK);
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        turniere.Runden().Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);

        var kopf = turniere.Kopf();
        kopf.WertSetzen("Variante", "geändert");
        kopf.Speichern();
        var runden = turniere.Runden();
        runden.Rundennamen.Should().Equal(GRUPPENPHASE);
        runden.SpeichernFreigegeben.Should().BeTrue("die Runde ist noch nicht gespeichert");

        kopf = turniere.Kopf();
        kopf.Eintrag(anderes, e => e).Activate(); // die Suche blendet das gezeigte Turnier aus
        app.Hauptfenster.UngespeichertAbbrechen();
        kopf.Wert("Name").Should().Be(name);
        runden = turniere.Runden();
        runden.Rundennamen.Should().Equal(GRUPPENPHASE);
        runden.Speichern();
        runden.Rundennamen.Should().Equal(GRUPPENPHASE);
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen(); // ungespeicherte Runden eines gescheiterten Tests hielten die folgenden auf (#834)
    }
}
