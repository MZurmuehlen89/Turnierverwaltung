using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Vorschläge für eingehende Übergangsregeln im Runden-Reiter (#167). Eigene Klasse und damit eigene
/// App-Sitzung, siehe <see cref="HandTurnier"/>.</summary>
public sealed class UebergangsVorschlagTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string ACHTELFINALE = "Achtelfinale";

    /// <summary>24 Teams in 6 Gruppen, 16 kommen weiter: das Achtelfinale bekommt „Platz 1–2 je Gruppe + 4 beste
    /// Dritte“ vorgeschlagen (K2, K6). Davor (erste Runde, vor der Übernahme) gibt es keinen Vorschlag bzw. eine Marke;
    /// „Übernehmen“ legt die Regeln im Editor an, gespeichert werden sie erst mit „Speichern“ (K7), danach steht „Regel“
    /// da und der Vorschlag ist weg.</summary>
    [Fact]
    public void Gruppenphase_UngleichmaessigVerteilt_VorschlagUebernehmenSpeichernNeuLaden()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", 24, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", 24, 16, gruppen: 6);
        runden.Anlegen(ACHTELFINALE, "K.o.-Runde", 16, 8);

        // Ohne Regel lässt sich der Aufbau nicht speichern (#720): Meldung an der Folgerunde, Speichern gesperrt.
        runden.FehlerAbwarten("lassen sich nicht gleichmäßig auf 6 Gruppen verteilen")
            .Should().ContainSingle();
        runden.SpeichernFreigabeAbwarten(false).Should().BeFalse("der Fehler sperrt das Speichern bis zur Übernahme");

        // Das Achtelfinale ist nach dem Anlegen schon gewählt; der Übergänge-Bereich klappt erst beim Wechsel der
        // Auswahl auf (früher ergab das das Speichern mit Neuladen), daher über die Gruppenphase dorthin wechseln.
        runden.Auswaehlen(GRUPPENPHASE);
        runden.Auswaehlen(ACHTELFINALE);
        runden.VorschlagTextAbwarten().Should().Be("Gruppenphase: Platz 1–2 je Gruppe, 4 beste 3. Plätze");
        runden.VorschlagHinweis.Should().NotBeEmpty("24 Teams verteilen sich nicht gleichmäßig auf 6 Gruppen");
        runden.MarkeAbwarten(ACHTELFINALE, "Vorschlag · Fehler").Should().Be("Vorschlag · Fehler");
        runden.MarkeAbwarten(GRUPPENPHASE, "").Should().BeEmpty("die erste Runde hat keinen Vorschlag");

        runden.VorschlagUebernehmen();
        runden.VorschlagVerschwindetAbwarten().Should().BeTrue("die Lücke ist geschlossen");
        runden.MarkeAbwarten(ACHTELFINALE, "Regel").Should().Be("Regel");
        runden.SpeichernFreigabeAbwarten(true).Should().BeTrue("die Übernahme ist eine ungespeicherte Änderung");
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.Speichern();

        app.Hauptfenster.MannschaftenOeffnen();
        var wieder = app.Hauptfenster.TurniereOeffnen();
        wieder.Kopf().Auswaehlen(name);
        var gespeichert = wieder.Runden();
        gespeichert.Auswaehlen(ACHTELFINALE);
        gespeichert.MarkeAbwarten(ACHTELFINALE, "Regel").Should().Be("Regel", "die Regeln sind gespeichert");
        gespeichert.VorschlagVerschwindetAbwarten().Should().BeTrue();
    }

    /// <summary>Entsteht der Vorschlag, während die Runde schon gewählt ist (frisch angelegt, Eingang danach getippt),
    /// klappt der Übergänge-Bereich von selbst auf und zeigt ihn (#726, K1) – ohne Wechsel der Auswahl.</summary>
    [Fact]
    public void Vorschlag_EntstehtBeiGleicherAuswahl_BereichKlapptAuf()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2); // bleibt gewählt, kein Wechsel der Auswahl

        runden.VorschlagTextAbwarten().Should().NotBeEmpty("der Bereich klappt beim Entstehen des Vorschlags auf");

        runden.VorschlagUebernehmen(); // Zustand sauber beenden: Regel übernehmen und speichern
        runden.Speichern();
    }

    /// <summary>Der Ribbon-Knopf „Vorschläge übernehmen“ legt die Regeln aller Runden auf einmal an und ist danach
    /// deaktiviert, nicht ausgeblendet (K8).</summary>
    [Fact]
    public void Ribbon_VorschlaegeUebernehmen_LegtAlleAnUndSperrtSichDanach()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        runden.Anlegen(HALBFINALE, "K.o.-Runde", 4, 2);
        runden.Anlegen(FINALE, "Finale", 2, 1);

        runden.VorschlaegeUebernehmenFreigabeAbwarten(true).Should().BeTrue("Halbfinale und Finale haben einen Vorschlag");
        runden.MarkeAbwarten(HALBFINALE, "Vorschlag").Should().Be("Vorschlag");
        runden.MarkeAbwarten(FINALE, "Vorschlag").Should().Be("Vorschlag");

        runden.AlleVorschlaegeUebernehmen();
        runden.VorschlaegeUebernehmenFreigabeAbwarten(false).Should().BeFalse("kein Vorschlag mehr offen");
        runden.MarkeAbwarten(HALBFINALE, "Regel").Should().Be("Regel");
        runden.MarkeAbwarten(FINALE, "Regel").Should().Be("Regel");
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.Speichern();
    }

    private const string LIGAPHASE = "Ligaphase";
    private const string PLAYOFFS = "Playoffs";

    /// <summary>Wie die Champions League ab 2024/25: Topf-Liga 36 → 24, danach K.-o. 16 → 8. Die Vorlagen belegen die
    /// K.-o.-Runde mit Platz 9–24, die Rechenregel schlägt Platz 1–16 vor (Unit-Test <c>SeedUebergangsVorschlagTests</c>).</summary>
    private RundenReiter TopfLigaMitPlayoffsAnlegen()
    {
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(EindeutigerName(), "2027", 36, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(LIGAPHASE, "Topf-Liga (Swiss-Modell)", 36, 24);
        runden.Anlegen(PLAYOFFS, "K.o.-Runde", 16, 8); // bleibt gewählt, der Bereich klappt von selbst auf (#726)
        return runden;
    }

    /// <summary>Zwei Optionen: keine ist vorgewählt, die Herkunft nennt Vorlage bzw. Rechenregel, „Vorschläge übernehmen“
    /// ist gesperrt, und „Übernehmen“ an der zweiten Option legt deren Regel an (#723, K2).</summary>
    [Fact]
    public void MehrereOptionen_ZweiteUebernehmen_LegtDieRechenregelAn()
    {
        var runden = TopfLigaMitPlayoffsAnlegen();

        runden.VorschlagOptionenAbwarten(2).Should().BeTrue("Vorlage und Rechenregel ergeben zwei Optionen");
        runden.VorschlagTextAbwarten(0).Should().Be("Ligaphase: Platz 9–24");
        runden.VorschlagTextAbwarten(1).Should().Be("Ligaphase: Platz 1–16");
        var herkuenfte = runden.VorschlagHerkuenfteAbwarten(2);
        herkuenfte[0].Should().Contain("UEFA Champions League");
        herkuenfte[1].Should().Contain("Rechenregel");
        runden.MarkeAbwarten(PLAYOFFS, "Vorschlag · Fehler").Should().Be("Vorschlag · Fehler", "keine Option ist vorgewählt, die Lücke im Eingang ist ein Fehler");
        runden.VorschlaegeUebernehmenFreigabeAbwarten(false).Should().BeFalse("keine Option ist eindeutig");

        runden.VorschlagUebernehmen(position: 1);
        runden.VorschlagVerschwindetAbwarten().Should().BeTrue("die Lücke ist geschlossen");
        runden.MarkeAbwarten(PLAYOFFS, "Regel").Should().Be("Regel");
        // Platz 1–16 allein verteilt nicht alle 24 Ausgangsteams der Ligaphase: Speichern geht erst mit weiteren Regeln.
        runden.FehlerAbwarten("verteilen zusammen 16 Mannschaften").Should().NotBeEmpty("die Regel hat 16 Plätze angelegt");
        runden.Abbrechen();
    }

    /// <summary>„Selbst anlegen“ öffnet ein leeres Regelformular ohne Quellrunde; der Vorschlag bleibt und die Marke
    /// bleibt „Vorschlag“, weil eine Regel ohne Quelle nicht zählt (#724, #723 K3).</summary>
    [Fact]
    public void SelbstAnlegen_OeffnetLeeresFormular_VorschlagBleibt()
    {
        var runden = TopfLigaMitPlayoffsAnlegen();
        runden.VorschlagOptionenAbwarten(2).Should().BeTrue();

        runden.VorschlagSelbstAnlegen();

        runden.RegelformularOffenAbwarten().Should().BeTrue();
        runden.RegelQuelle.Should().BeEmpty("das Formular ist leer, ohne Quellrunde");
        runden.VorschlagTextAbwarten().Should().NotBeEmpty("der Vorschlag bleibt stehen");
        runden.MarkeAbwarten(PLAYOFFS, "Vorschlag").Should().Be("Vorschlag", "eine Regel ohne Quelle zählt nicht");

        runden.Abbrechen(); // die unvollständige Regel soll nicht gespeichert werden
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
