using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.MiniTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Nebenwege der Auslosung (#533): zurücksetzen und neu losen, bei der Ziehung von Hand den letzten Zug
/// zurücknehmen und abbrechen, im TV-Modus den Rest sofort anzeigen, und eine Auslosungs-Regel, deren Wirkung im
/// Spielplan sichtbar wird. Jeder Test legt sein eigenes Mini-Turnier an.</summary>
public sealed class AuslosungsNebenwegeTests(TurnierverwaltungApp app)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    /// <summary>Nach dem Zurücksetzen lässt sich neu losen, ohne dass Spiele doppelt im Spielplan stehen.</summary>
    [Fact]
    public void Zuruecksetzen_UndNeuLosen_ErgibtEinenEinfachenSpielplan()
    {
        var (turnier, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.Durchfuehren();

        auslosung.Zuruecksetzen();
        auslosung.Status.Should().Be(AuslosungReiter.VORBEREITUNG);

        auslosung.Durchfuehren();
        auslosung.Status.Should().Be(AuslosungReiter.ABGESCHLOSSEN);
        GruppenphaseSpiele(turnier).Should().HaveCount(SPIELE_GRUPPENPHASE);
    }

    [Fact]
    public void HandZiehung_LetzterZugZurueckgenommen_StehtWiederAmAnfang()
    {
        var (_, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster, "Manuell");
        auslosung.HandZiehungStarten();
        string anfangsAnsage = auslosung.HandAnsage;

        auslosung.HandEinenSchrittZiehen();
        auslosung.HandAnsage.Should().NotBe(anfangsAnsage, "der Zug ist angenommen");

        auslosung.HandZugZuruecknehmen(anfangsAnsage);
        auslosung.HandFortschritt.Should().Be($"0 von {TEAMS} Teams gezogen");
    }

    /// <summary>Nach dem ersten Zug fragt Abbrechen nach: „Nein“ lässt die Ziehung laufen, „Ja“ verwirft sie, und die
    /// Auslosung steht wieder in der Vorbereitung.</summary>
    [Fact]
    public void HandZiehung_Abbrechen_VerwirftErstNachBestaetigung()
    {
        var (_, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster, "Manuell");
        auslosung.HandZiehungStarten();
        auslosung.HandEinenSchrittZiehen();
        string ansage = auslosung.HandAnsage;

        auslosung.HandZiehungAbbrechen(bestaetigen: false);
        auslosung.HandAnsage.Should().Be(ansage, "„Nein“ lässt die Ziehung weiterlaufen");

        auslosung.HandZiehungAbbrechen(bestaetigen: true);
        auslosung.HandAnsage.Should().BeEmpty("die Ziehung ist beendet");
        auslosung.Status.Should().Be(AuslosungReiter.VORBEREITUNG);
    }

    [Fact]
    public void TvZiehung_RestSofortAnzeigen_ZeigtDasVollstaendigeErgebnis()
    {
        var (turnier, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.MitTvModusManuellDurchfuehren();

        auslosung.RestSofortAnzeigen();

        var gezogen = auslosung.ZiehungsErgebnis().Values.SelectMany(t => t).ToList();
        gezogen.Should().OnlyHaveUniqueItems().And.HaveCount(TEAMS);
        GruppenphaseSpiele(turnier).SelectMany(s => new[] { s.Heim, s.Auswaerts }).Distinct()
            .Should().BeEquivalentTo(gezogen);
    }

    /// <summary>Die Regel „Konföderationsverteilung“ lässt sich setzen, die Auslosung läuft durch, der Spielplan steht.
    /// Dass die Südamerikaner in verschiedene Gruppen kommen, prüft <c>KonfoederationsverteilungTests</c> als Unit-Test (#774).</summary>
    [Fact]
    public void Konfoederationsverteilung_AuslosungLaeuftDurch()
    {
        var (turnier, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.RegelSetzen("Konfoederationsverteilung", aktiv: true);

        auslosung.Durchfuehren();

        GruppenphaseSpiele(turnier).Should().HaveCount(SPIELE_GRUPPENPHASE);
    }

    /// <summary>Eine abgeschlossene Auslosung lässt keine Regeländerung zu (#626): die Schalter sind gesperrt und
    /// werden nach dem Zurücksetzen wieder frei – davor und danach, nicht nur dazwischen.</summary>
    [Fact]
    public void Regelschalter_AbgeschlosseneAuslosung_Gesperrt_NachZuruecksetzenFrei()
    {
        var (_, auslosung) = GruppenauslosungVorbereiten(app.Hauptfenster);
        auslosung.RegelBedienbar("KeinGleichesLand").Should().BeTrue("die Auslosung ist noch in Vorbereitung");

        auslosung.Durchfuehren();
        auslosung.RegelBedienbar("KeinGleichesLand").Should().BeFalse("eine abgeschlossene Auslosung ist nicht änderbar");

        auslosung.Zuruecksetzen();
        auslosung.RegelBedienbar("KeinGleichesLand").Should().BeTrue("nach dem Zurücksetzen ist sie wieder offen");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private static IReadOnlyList<SpielZeile> GruppenphaseSpiele(TurnierdurchfuehrungSeite turnier) =>
        turnier.SpieleDerRunde(GRUPPENPHASE);
}
