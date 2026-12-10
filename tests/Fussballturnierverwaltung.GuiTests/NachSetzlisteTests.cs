using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Auslosungsart „Nach Setzliste“ (#563, aus #532 nachgeholt), an der Vorlage „UEFA Nations League Liga A“:
/// Topf 1 ist die Setzliste, seine Reihenfolge (beim automatischen Befüllen der Rang) die Setzreihenfolge. In der
/// Gruppenphase führen die Gesetzten der Reihe nach Gruppe A–D an. Die Regel selbst und die Paarungen des
/// Viertelfinales prüft <c>NationsLeagueAuslosungTests</c> als Unit-Test (#775); hier bleibt die Verdrahtung: Die
/// TV-Ziehung der App zeigt die Gruppen in Setzreihenfolge.</summary>
public sealed class NachSetzlisteTests(TurnierverwaltungApp app, TestDatenbank datenbank)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORLAGE = "UEFA Nations League Liga A";
    private const string VARIANTE = "16 Teams · ab 2024/25";
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string NACH_SETZLISTE = "Nach Setzliste";

    /// <summary>16 UEFA-Nationalmannschaften in Ranglistenreihenfolge; die ersten vier kommen in Topf 1.</summary>
    private static readonly string[] _nationen =
    [
        "Spanien", "Frankreich", "England", "Portugal", "Belgien", "Niederlande", "Italien", "Deutschland",
        "Kroatien", "Schweiz", "Dänemark", "Österreich", "Ungarn", "Serbien", "Polen", "Schottland",
    ];

    [Fact]
    public async Task Gesetzte_FuehrenInDerTvZiehungDieGruppenInReihenfolgeAn()
    {
        string rangliste = await TestRanglisten.NationenAnlegenAsync(datenbank, _nationen);
        var turnier = app.Hauptfenster.TurnierAusVorlageAnlegen(VORLAGE, VARIANTE);

        var gruppen = GruppenAuslosen(turnier, rangliste);

        gruppen.Should().HaveCount(4);
        gruppen.Values.Select((teams, i) => (teams, gesetzt: _nationen[i])).Should().AllSatisfy(g =>
            g.teams.Should().Contain(g.gesetzt, "Topf 1 belegt die Gruppen A–D in Setzreihenfolge"));
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    /// <summary>Lost die Gruppenphase über die TV-Ziehung aus — sie zeigt die Gruppen in der Reihenfolge A–D.</summary>
    private static IReadOnlyDictionary<string, IReadOnlyList<string>> GruppenAuslosen(
        TurnierdurchfuehrungSeite turnier, string rangliste)
    {
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(GRUPPENPHASE, NACH_SETZLISTE);
        auslosung.RanglisteWaehlen(rangliste);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.MitTvModusManuellDurchfuehren();
        auslosung.RestSofortAnzeigen();
        return auslosung.ZiehungsErgebnis();
    }
}
