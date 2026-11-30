using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>Bezeichnung und offene Plätze einer Gruppentabelle nach der Turnierregel (#710).</summary>
public class GruppenTabelleBezeichnungTests
{
    private static readonly TurnierRunde _vorrunde  = new() { Id = 1, Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase };
    private static readonly TurnierRunde _zwischen  = new() { Id = 2, Reihenfolge = 2, Rundenart = Rundenart.Gruppenphase };
    private static readonly TurnierRunde _halbfinale = new() { Id = 3, Reihenfolge = 3, Rundenart = Rundenart.KoRunde };

    [Fact]
    public void Standard_Buchstaben() =>
        new GruppenTabelle(3, []).Bezeichnung.Should().Be("Gruppe C");

    [Fact]
    public void ErsteVonZweiGruppenphasen_Nummern()
    {
        var tabelle = new GruppenTabelle(3, []).FuerAnzeige(_vorrunde, [_vorrunde, _zwischen, _halbfinale]);

        tabelle.Bezeichnung.Should().Be("Gruppe 3");
    }

    [Fact]
    public void ZweiteVonZweiGruppenphasen_BuchstabenUndOffenePlaetzeUebersetzt()
    {
        var tabelle = new GruppenTabelle(1, []) { OffenePlaetze = ["1. Gruppe C", "Sieger Quali 6"] }
            .FuerAnzeige(_zwischen, [_vorrunde, _zwischen, _halbfinale]);

        tabelle.Bezeichnung.Should().Be("Gruppe A");
        tabelle.OffenePlaetze.Should().Equal("1. Gruppe 3", "Sieger Quali 6");
    }

    [Fact]
    public void EineGruppenphase_AllesWieBisher()
    {
        var tabelle = new GruppenTabelle(2, []) { OffenePlaetze = ["1. Gruppe C"] }
            .FuerAnzeige(_vorrunde, [_vorrunde, _halbfinale]);

        tabelle.Bezeichnung.Should().Be("Gruppe B");
        tabelle.OffenePlaetze.Should().Equal("1. Gruppe C");
    }
}
