using FluentAssertions;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>#729 (K5): Das Rundenformular bietet als Standard-Rangliste nur Mannschafts-Ranglisten an, keine
/// Länder-Ranglisten. Eigene Klasse und damit eigene App-Sitzung: die Ranglisten entstehen vor dem ersten Öffnen des
/// Formulars, das seine Auswahl einmal lädt. Land- und Verband-Editor und die Lostöpfe nutzen dieselben Abfragen des
/// Ranglisten-Dienstes (Unit-Test <c>RanglisteServiceLaenderTests</c>), ohne eigenes Szenario.</summary>
public sealed class LaenderRanglisteAuswahlTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public async Task Rundenformular_BietetNurMannschaftsRanglistenAn()
    {
        string laender = await TestRanglisten.LaenderAnlegenAsync(datenbank, ["England", "Italien", "Spanien"]);
        string mannschaften = await TestRanglisten.NationenAnlegenAsync(datenbank, ["Spanien", "Frankreich"]);

        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen($"GuiTest {Guid.NewGuid().ToString("N")[..8]}", "2027", TEAMS, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen("Ligarunde", "Liga", 4, 2);

        var angebot = runden.StandardRanglistenAngebot();

        angebot.Should().Contain(a => a!.StartsWith(mannschaften), "Mannschafts-Ranglisten sind wählbar");
        angebot.Should().NotContain(a => a!.StartsWith(laender), "Länder-Ranglisten sind nicht wählbar");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
