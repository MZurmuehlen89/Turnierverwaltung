using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>Issue #617: Mutationslücken in <c>GruppenRechner</c> – Reihenfolge der Gruppen nach erster Spielnummer
/// (Rückfall ohne gespeicherte Gruppennummer) und Platzhalternamen offener Plätze.</summary>
public class GruppenRechnerTests
{
    private static Spiel Paarung(int nummer, int heim, int gast) =>
        new() { Spielnummer = nummer, HeimMannschaftId = heim, AuswaertsMannschaftId = gast };

    [Fact]
    public void GruppenErmitteln_OhneGruppennummer_OrdnetNachKleinsterSpielnummerDerGruppe()
    {
        // Gruppe X = Teams 1, 2, 3 (erstes Spiel Nr. 1, Team 3 erst in Nr. 10, Team 2 in Nr. 11 noch einmal),
        // Gruppe Y = Teams 4, 5 (Nr. 3 und 4). Kleinste Spielnummer: X = 1, Y = 3 → X ist Gruppe 1.
        // Eingabe bewusst mit Y zuerst; ein offenes Spiel (Team 1 gegen Platzhalter) darf nichts verbinden.
        var gruppeY1 = Paarung(3, 4, 5);
        var gruppeY2 = Paarung(4, 5, 4);
        var x1 = Paarung(1, 1, 2);
        var x2 = Paarung(10, 3, 1);
        var x3 = Paarung(11, 2, 3);
        var offen = new Spiel { Spielnummer = 12, HeimMannschaftId = 1, AuswaertsPlatzhalterName = "Sieger Z" };

        var gruppen = GruppenRechner.GruppenErmitteln([gruppeY1, gruppeY2, x1, x2, x3, offen]);

        gruppen.Select(g => g.Nummer).Should().Equal(1, 2);
        gruppen[0].Spiele.Select(s => s.Spielnummer).Should().Equal(1, 10, 11, 12);
        gruppen[1].Spiele.Select(s => s.Spielnummer).Should().Equal(3, 4);
    }

    [Fact]
    public void GruppenErmitteln_OhneGruppennummer_ZaehltBeiRueckspielenDasErsteSpielJedesTeams()
    {
        // Gruppe X = Teams 1, 2: Nr. 1 und Rückspiel Nr. 10; Gruppe Y = Teams 3, 4: Nr. 3 und 4.
        // Erste Spielnummer: X = 1, Y = 3 → X ist Gruppe 1. Tötet den Mutanten „Spiele absteigend durchgehen“:
        // dann zählte für X das Rückspiel (10) und Y käme zuerst.
        var gruppen = GruppenRechner.GruppenErmitteln(
            [Paarung(3, 3, 4), Paarung(4, 4, 3), Paarung(1, 1, 2), Paarung(10, 2, 1)]);

        gruppen[0].Spiele.Select(s => s.Spielnummer).Should().Equal(1, 10);
        gruppen[1].Spiele.Select(s => s.Spielnummer).Should().Equal(3, 4);
    }

    [Fact]
    public void OffenePlaetze_SpielreihenfolgeUndNurPlatzhalterOhneMannschaft()
    {
        // Nr. 2 und Nr. 1 absichtlich vertauscht übergeben. Ein Platzhaltername bei bereits feststehender
        // Mannschaft (Nr. 2 heim, Nr. 1 auswärts) zählt nicht.
        var nr2 = new Spiel
        {
            Spielnummer = 2, HeimMannschaftId = 1, HeimPlatzhalterName = "Alt-Heim",
            AuswaertsPlatzhalterName = "B2"
        };
        var nr1 = new Spiel
        {
            Spielnummer = 1, HeimPlatzhalterName = "A1",
            AuswaertsMannschaftId = 2, AuswaertsPlatzhalterName = "Alt-Gast"
        };

        GruppenRechner.OffenePlaetze([nr2, nr1]).Should().Equal("A1", "B2");
    }

    [Fact]
    public void OffenePlaetze_LeereNamenUndDoppelteOhneGrossKleinSindWeg()
    {
        var spiele = new[]
        {
            new Spiel { Spielnummer = 1, HeimPlatzhalterName = "A1", AuswaertsPlatzhalterName = " " },
            new Spiel { Spielnummer = 2, HeimPlatzhalterName = "a1", AuswaertsPlatzhalterName = null }
        };

        GruppenRechner.OffenePlaetze(spiele).Should().Equal("A1");
    }
}
