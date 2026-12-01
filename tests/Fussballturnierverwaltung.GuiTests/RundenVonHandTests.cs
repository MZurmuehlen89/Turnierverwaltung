using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Runden eines Turniers ohne Vorlage pflegen (#531). Eigene Klasse und damit eigene App-Sitzung, siehe
/// <see cref="HandTurnier"/>.</summary>
public sealed class RundenVonHandTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    /// <summary>Runden anlegen, umbenennen und entfernen; die Live-Prüfung sperrt Speichern bei unstimmigen Zahlen.
    /// Nach dem Speichern und erneuten Öffnen stehen genau die gespeicherten Runden da.</summary>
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
        runden.SpeichernFreigabeAbwarten(false).Should().BeFalse();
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
    /// Meldungsleiste wählt die Runde – beim Feldfehler fokussiert er das Feld, bei der Rundenkette nur die Runde.</summary>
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
        Feldmarkierung.FehlerAbwarten(runden.Feld("Ausgang"), "").Should().BeEmpty();
        runden.FehlerAnzahlAbwarten(HALBFINALE, "2").Should().Be("2", "ungerader Eingang und die Rundenkette");
        runden.FehlerAnzahlAbwarten(FINALE, "").Should().BeEmpty();

        runden.Auswaehlen(FINALE);
        runden.Meldungen.Anspringen(UNGERADE);
        runden.GezeigteRundeAbwarten(HALBFINALE).Should().Be(HALBFINALE);
        Feldmarkierung.FokusAbwarten(runden.Feld("Eingang")).Should().BeTrue("der Klick springt ins Feld");

        runden.Auswaehlen(FINALE);
        runden.Meldungen.Anspringen(KETTE);
        runden.GezeigteRundeAbwarten(HALBFINALE).Should().Be(HALBFINALE, "die Rundenkette zeigt die Runde");

        runden.Ausfuellen(HALBFINALE, "K.o.-Runde", 4, 2);
        Feldmarkierung.FehlerAbwarten(runden.Feld("Eingang"), "").Should().BeEmpty();
        runden.FehlerAnzahlAbwarten(HALBFINALE, "").Should().BeEmpty();
    }

    /// <summary>Fehler in einer Übergangsregel (#601): die Zeile ist markiert, die Quellrunde zählt ihn; ein Klick in der
    /// Leiste wählt die Quellrunde, öffnet die Regel und springt in die Zeile.</summary>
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
        Feldmarkierung.FehlerAbwarten(runden.RegelFeld("PlatzBis", 1), "").Should().BeEmpty();
        runden.FehlerAnzahlAbwarten(GRUPPENPHASE, "2").Should().Be("2", "die Zeile und die ausgehende Summe");

        runden.RegelSchliessen();
        runden.Auswaehlen(HALBFINALE);
        runden.Meldungen.Anspringen(ZU_GROSS);
        runden.GezeigteRundeAbwarten(GRUPPENPHASE).Should().Be(GRUPPENPHASE);
        runden.RegelformularOffenAbwarten().Should().BeTrue("der Klick öffnet die Regel");
        Feldmarkierung.FokusAbwarten(runden.RegelFeld("PlatzBis", 0)).Should().BeTrue("und springt in die Zeile");
    }

    /// <summary>Spielbedeutung (#668, K7): eine neue Runde steht auf „normal“; der Wechsel der Rundenart belegt neu vor
    /// (Finale hoch, Spiel um Platz 3 gering, sonst normal), ein von Hand gewählter Wert wird gespeichert.</summary>
    [Fact]
    public void Spielbedeutung_FolgtDerRundenart_UndWirdGespeichert()
    {
        const string NORMAL = "normal";
        const string HOCH = "hoch – beide Teams spielen vorsichtig";
        const string GERING = "gering – es wird offen gespielt";
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.SpielbedeutungAbwarten(NORMAL).Should().Be(NORMAL, "davor: Gruppenphase ohne Vorbelegung");
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.SpielbedeutungAbwarten(NORMAL).Should().Be(NORMAL);
        runden.Anlegen(FINALE, "Finale", 2, 1);
        runden.SpielbedeutungAbwarten(HOCH).Should().Be(HOCH);

        runden.RundenartWaehlen("Spiel um Platz 3");
        runden.SpielbedeutungAbwarten(GERING).Should().Be(GERING);
        runden.RundenartWaehlen("K.o.-Runde");
        runden.SpielbedeutungAbwarten(NORMAL).Should().Be(NORMAL);
        runden.RundenartWaehlen("Finale");
        runden.SpielbedeutungAbwarten(HOCH).Should().Be(HOCH);

        runden.Auswaehlen(HALBFINALE);
        runden.SpielbedeutungWaehlen(GERING);
        runden.SpielbedeutungAbwarten(GERING).Should().Be(GERING);
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        var gespeichert = wieder.Runden();
        gespeichert.Auswaehlen(HALBFINALE);
        gespeichert.SpielbedeutungAbwarten(GERING).Should().Be(GERING, "von Hand gewählt und gespeichert");
        gespeichert.Auswaehlen(FINALE);
        gespeichert.SpielbedeutungAbwarten(HOCH).Should().Be(HOCH);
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
    /// Speichern und erneutem Öffnen stehen.</summary>
    [Fact]
    public void Uebergangsregel_PlatzVonUndBis_BleibenNachDemSpeichernErhalten()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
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
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
