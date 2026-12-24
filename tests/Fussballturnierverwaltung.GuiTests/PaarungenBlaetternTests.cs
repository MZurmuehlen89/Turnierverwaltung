using System.Text.RegularExpressions;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Paarungen der K.-o.-Runde im Auslosungsergebnis, die nicht auf eine Seite passen, werden geblättert
/// (#407, #507). Eine Seite fasst höchstens 16 Paarungen je Spalte und mindestens zwei Spalten; 68 Paarungen
/// brauchen also bis zu einer Fensterbreite von rund 2000 Pixeln mehrere Seiten. Die Aufteilung selbst ist im Unit-Test
/// (<c>PaarungsSpaltenAufteilungTests</c>) belegt, hier geht es um die Verdrahtung: Leiste sichtbar, Seitenanzeige,
/// Weiter/Zurück. Ausgangszustand: von Hand angelegtes Turnier mit einer einzigen K.-o.-Runde.</summary>
public sealed class PaarungenBlaetternTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string RUNDE = "1. Runde";
    private const int TEAMS_IN_RUNDE = 136;
    private const int PAARUNGEN = TEAMS_IN_RUNDE / 2;

    [Fact]
    public void KoRundeMitVielenPaarungen_BlaettertSeitenweise()
    {
        var auslosung = KoAuslosungDurchfuehren();

        var ersteSeite = Seite(auslosung.PaarungenSeitentext);
        ersteSeite.Von.Should().Be(1);
        ersteSeite.Bis.Should().BeLessThan(PAARUNGEN, "nicht alle Paarungen passen auf die erste Seite");
        ersteSeite.Gesamt.Should().Be(PAARUNGEN);
        auslosung.PaarungenZurueckMoeglich.Should().BeFalse("auf der ersten Seite gibt es kein Zurück");
        auslosung.PaarungenWeiterMoeglich.Should().BeTrue();

        auslosung.PaarungenBlaettern(vor: true);

        var zweiteSeite = Seite(auslosung.PaarungenSeitentext);
        zweiteSeite.Von.Should().Be(ersteSeite.Bis + 1, "die zweite Seite setzt dort fort, wo die erste endet");
        auslosung.PaarungenZurueckMoeglich.Should().BeTrue();

        auslosung.PaarungenBlaettern(vor: false);

        Seite(auslosung.PaarungenSeitentext).Should().Be(ersteSeite, "Zurück führt auf die erste Seite");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private AuslosungReiter KoAuslosungDurchfuehren()
    {
        // Turnier und Auslosung entstehen über die Dienste (#784); geprüft wird das Blättern im Auslosungsergebnis.
        string name = EindeutigerName();
        app.Aufbau.TurnierVonHand(name, TEAMS_IN_RUNDE, REGELWERK,
            [new(RUNDE, Rundenart.KoRunde, TEAMS_IN_RUNDE, PAARUNGEN, null)], []);
        app.Aufbau.AuslosungDurchfuehren(name, RUNDE, rangliste: MiniTurnier.RANGLISTE);

        var auslosung = app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name).Auslosung();
        auslosung.Waehlen(RUNDE);
        return auslosung;
    }

    private static (int Von, int Bis, int Gesamt) Seite(string text)
    {
        var treffer = Regex.Match(text, @"^Paarungen (\d+)–(\d+) von (\d+)$");
        treffer.Success.Should().BeTrue($"Seitenanzeige „{text}“ hat die Form „Paarungen x–y von z“");
        return (int.Parse(treffer.Groups[1].Value), int.Parse(treffer.Groups[2].Value), int.Parse(treffer.Groups[3].Value));
    }
}
