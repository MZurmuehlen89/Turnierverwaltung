using FluentAssertions;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>#577 (K6, K7): Die Topfregel einer Runde ist ohne Standard-Rangliste gesperrt; Länder-Rangliste und Anzahl
/// stehen nur bei der dritten Regel im Formular, und ohne Länder-Rangliste lässt sie sich nicht speichern. Eigene
/// Klasse und damit eigene App-Sitzung: die Ranglisten entstehen vor dem ersten Öffnen des Formulars, das seine
/// Auswahl einmal lädt.</summary>
public sealed class TopfregelTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string NACH_RANGLISTE = "Nach Rangliste";
    private const string MEISTER_REGEL = "Titelverteidiger und Meister der Top-Länder";
    private const string DATUM = " (01.01.2026)";

    [Fact]
    public async Task Topfregel_GesperrtOhneRangliste_DritteRegelBrauchtLaenderRangliste()
    {
        string laender = await TestRanglisten.LaenderAnlegenAsync(datenbank, ["England", "Italien", "Spanien"]);
        string mannschaften = await TestRanglisten.NationenAnlegenAsync(datenbank, ["Spanien", "Frankreich"]);

        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen($"GuiTest {Guid.NewGuid().ToString("N")[..8]}", "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen("Ligarunde", "Liga", 4, 2);
        runden.AuslosungBereichOeffnen();

        // K7: ohne Standard-Rangliste gesperrt und auf „Nach Rangliste“
        runden.TopfregelFreigegeben.Should().BeFalse();
        runden.Topfregel.Should().Be(NACH_RANGLISTE);
        runden.MeisterRegelSichtbar.Should().BeFalse();

        runden.StandardRanglisteWaehlen(mannschaften + DATUM);
        runden.TopfregelFreigegeben.Should().BeTrue();
        runden.MeisterRegelSichtbar.Should().BeFalse("Länder-Rangliste und Anzahl gehören nur zur dritten Regel");

        runden.TopfregelWaehlen(MEISTER_REGEL);
        runden.MeisterRegelSichtbar.Should().BeTrue();

        // K6: ohne Länder-Rangliste nicht speicherbar, mit Länder-Rangliste und Anzahl schon
        runden.FehlerAbwarten("braucht eine Länder-Rangliste")
            .Should().Contain(f => f.Contains("braucht eine Länder-Rangliste", StringComparison.Ordinal));
        runden.SpeichernFreigabeAbwarten(false).Should().BeFalse();

        runden.LaenderRanglisteWaehlen(laender + DATUM);
        runden.MeisterAnzahlSetzen(2);
        runden.KeineFehlerAbwarten().Should().BeEmpty();
        runden.SpeichernFreigabeAbwarten(true).Should().BeTrue();
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
