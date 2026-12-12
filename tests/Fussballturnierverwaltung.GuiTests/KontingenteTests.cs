using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Landes-Quoten als Kontingente im Turnierkopf (#572): Speichern und erneutes Öffnen über PostgreSQL, der
/// Sprung der Meldungsleiste in den zugeklappten Bereich. Was die Zeilen anbieten und rechnen (Spielklasse und Startplatz
/// aus der Ligapyramide, Platzbereich in „ergibt“, freie Plätze, Pokalsieger, Land ohne Pyramide), prüft
/// <c>TurnierQuotenViewModelTests</c> (#782). Das Turnier kommt aus <see cref="KontingentTurnier"/>; der Seed bleibt
/// unverändert.</summary>
public sealed class KontingenteTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string BUNDESLIGA = "1 · Bundesliga";
    private const string POKALSIEGER = "Pokalsieger";

    /// <summary>Zwei Kontingente Deutschlands: Bundesliga Plätze 1–4 und der Pokalsieger (#583), der hinter ihnen nachrückt
    /// (der Seed setzt den VfB Stuttgart). Nach dem Speichern und erneuten Öffnen stehen beide unverändert da; die
    /// Pokalsieger-Zeile entfernt, gespeichert und neu geöffnet, bleibt nur die erste.</summary>
    [Fact]
    public void Kontingente_BleibenNachSpeichernUndOeffnenErhalten_UndEntfernenWirkt()
    {
        var (turniere, name) = TurnierAnlegen();
        var quoten = turniere.Quoten();
        quoten.Aufklappen();

        quoten.LandHinzufuegen();
        quoten.LandWaehlen(0, "Deutschland");
        quoten.SpielklasseWaehlen(0, BUNDESLIGA);
        quoten.AnzahlSetzen(0, 4);
        var erstes = new QuotenZeile("Deutschland", BUNDESLIGA, true, 1, "Bundesliga, Plätze 1–4");
        Abwarten(() => quoten.Zeile(0) == erstes);
        quoten.Zeile(0).Should().Be(erstes);

        quoten.LandHinzufuegen();
        quoten.LandWaehlen(1, "Deutschland");
        Abwarten(() => quoten.Zeile(1).Spielklasse == BUNDESLIGA);
        quoten.SpielklasseWaehlen(1, POKALSIEGER);
        var pokal = new QuotenZeile("Deutschland", POKALSIEGER, true, 5, "VfB Stuttgart, sonst Bundesliga ab Platz 5");
        Abwarten(() => quoten.Zeile(1) == pokal);
        quoten.Zeile(1).Should().Be(pokal, "nachgerückt wird hinter dem Bundesliga-Kontingent");
        // Bindungen: Sperre der Anzahl, freie Plätze und die Sperre der Spielklasse ohne Ligapyramide
        quoten.AnzahlWaehlbar(1).Should().BeFalse("der Pokalsieger hat genau einen Platz");
        Abwarten(() => quoten.FreiePlaetze == "31 freie Plätze");
        quoten.FreiePlaetze.Should().Be("31 freie Plätze", "36 Plätze in der Ligaphase, 5 davon für Deutschland");
        quoten.LandHinzufuegen();
        quoten.LandWaehlen(2, "Griechenland");
        Abwarten(() => !quoten.Zeile(2).SpielklasseWaehlbar);
        quoten.Zeile(2).SpielklasseWaehlbar.Should().BeFalse("ohne Ligapyramide gibt es keine Spielklasse");
        quoten.Entfernen(2);
        Abwarten(() => quoten.Zeilen == 2);

        turniere.Kopf().Speichern();
        (turniere, quoten) = ErneutOeffnen(name, zeilen: 2);
        new[] { quoten.Zeile(0), quoten.Zeile(1) }.Should().BeEquivalentTo([erstes, pokal]);

        // Entfernen (#662, K6): die zweite Zeile ist nach Speichern und erneutem Öffnen weg, die erste bleibt
        quoten.Entfernen(1);
        turniere.Kopf().Speichern();
        (_, quoten) = ErneutOeffnen(name, zeilen: 1);
        quoten.Zeile(0).Should().Be(erstes, "nur das entfernte Kontingent ist weg");
    }

    /// <summary>Live-Prüfung der Quoten (#595): Ein Kontingent, das nicht in die Spielklasse passt, markiert „ab Platz“
    /// und sperrt Speichern. Bei zugeklapptem Bereich klappt der Klick auf den Fehler in der Meldungsleiste ihn auf und
    /// setzt den Fokus ins Feld. Danach wird die Zeile gültig gespeichert – die Klasse fährt ohne offene Änderung fort.</summary>
    [Fact]
    public void KontingentPasstNicht_MarkiertAbPlatz_UndDieLeisteSpringtInDenZugeklapptenBereich()
    {
        const string PASST_NICHT = "Deutschland: 20 Team(s) ab Platz 1 passen nicht in Spielklasse 1.";
        var (turniere, _) = TurnierAnlegen();
        var quoten = turniere.Quoten();
        quoten.Aufklappen();
        quoten.LandHinzufuegen();
        quoten.LandWaehlen(0, "Deutschland");
        quoten.SpielklasseWaehlen(0, BUNDESLIGA);
        Abwarten(() => quoten.Zeile(0).Spielklasse == BUNDESLIGA);

        quoten.AnzahlSetzen(0, 20);
        turniere.KopfFehlerAbwarten(PASST_NICHT).Should().Equal(PASST_NICHT);
        Feldmarkierung.FehlerAbwarten(quoten.AbPlatzFeld(0), PASST_NICHT).Should().Be(PASST_NICHT);
        var kopf = turniere.Kopf();
        Abwarten(() => !kopf.SpeichernFreigegeben);
        kopf.SpeichernFreigegeben.Should().BeFalse("ein Kontingent passt nicht");

        quoten.Zuklappen();
        kopf.Meldungen.Anspringen(PASST_NICHT);
        Feldmarkierung.FokusAbwarten(quoten.AbPlatzFeld(0)).Should().BeTrue("der Klick klappt die Quoten auf und springt ins Feld");

        quoten.AnzahlSetzen(0, 4);
        Feldmarkierung.FehlerAbwarten(quoten.AbPlatzFeld(0), "").Should().BeEmpty();
        kopf.Speichern();
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private (TurnierlisteSeite Turniere, string Name) TurnierAnlegen() => KontingentTurnier.Anlegen(app);

    /// <summary>Verlässt die Seite, öffnet das Turnier wieder und wartet auf die gespeicherten Zeilen. Wer danach
    /// speichert, nutzt die gelieferte Seite: ein erneutes „Turniere öffnen“ bei ungespeicherter Änderung ließe die App
    /// nach „Ungespeicherte Änderungen“ fragen.</summary>
    private (TurnierlisteSeite Turniere, QuotenBereich Quoten) ErneutOeffnen(string name, int zeilen)
    {
        app.Hauptfenster.MannschaftenOeffnen();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var quoten = turniere.Quoten();
        quoten.Aufklappen();
        Abwarten(() => quoten.Zeilen == zeilen);
        quoten.Zeilen.Should().Be(zeilen, "so viele Kontingente sind gespeichert");
        return (turniere, quoten);
    }

    private static void Abwarten(Func<bool> erfuellt) => KontingentTurnier.Abwarten(erfuellt);
}
