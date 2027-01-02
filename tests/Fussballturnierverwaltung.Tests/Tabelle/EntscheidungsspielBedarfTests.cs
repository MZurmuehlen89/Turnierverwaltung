using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Tabelle.EntscheidungsspielTestdaten;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>#484 K1, K2, K9: Wann welches Entscheidungsspiel ansteht.</summary>
public class EntscheidungsspielBedarfTests
{
    private static readonly Entscheidungsspielrahmen _titelUndAbstieg = new(
        [Abstieg(4)], LigaOhneUebergang: true,
        [Regel(EntscheidungsspielAnlass.Titel), Regel(EntscheidungsspielAnlass.Abstieg)]);

    private static EntscheidungsspielStand Stand(Entscheidungsspielrahmen rahmen, params Spiel[] spiele)
    {
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, LigaRegeln(rahmen));
        return new EntscheidungsspielStand(
            null, tabelle, rahmen.Grenzen(null, tabelle.Count), EntscheidungsspielTrennung.Paarungen(spiele),
            RangPrognose.AllesGespielt(new TurnierRunde { Rundenart = Rundenart.Liga }, EntscheidungsspielTrennung.Regulaer(spiele)));
    }

    private static (int Platz, int Besser, int Schlechter)[] Paarungen(EntscheidungsspielStand stand) =>
        [.. stand.Soll().Select(s => (s.Grenze.Platz, s.BesserPlatziert.Id, s.SchlechterPlatziert.Id))];

    [Fact]
    public void GleichstandAnZweiGrenzen_ErgibtJeEinSpiel()
    {
        Paarungen(Stand(_titelUndAbstieg, ZweiGleichstaende())).Should().Equal((1, 1, 2), (3, 3, 4));
    }

    [Fact]
    public void EinRegulaeresSpielOffen_ErgibtKeines()
    {
        Spiel[] spiele = [.. ZweiGleichstaende()[..5], Spiel(3, 4)];

        Paarungen(Stand(_titelUndAbstieg, spiele)).Should().BeEmpty();
    }

    [Fact]
    public void GleichstandOhneGrenze_ErgibtKeines()
    {
        var nurQualifikation = _titelUndAbstieg with { LigaOhneUebergang = false, Zonen = [] };

        Paarungen(Stand(nurQualifikation, ZweiGleichstaende())).Should().BeEmpty();
    }

    [Fact]
    public void AnlassOhneRegel_ErgibtKeines()
    {
        var nurTitel = _titelUndAbstieg with { Regeln = [Regel(EntscheidungsspielAnlass.Titel)] };

        Paarungen(Stand(nurTitel, ZweiGleichstaende())).Should().Equal((1, 1, 2));
    }

    [Fact]
    public void DreiTeamsUeberZweiGrenzen_SpielenZuerstNurUmDieObere()
    {
        var rahmen = _titelUndAbstieg with { Zonen = [Abstieg(3)] };

        Paarungen(Stand(rahmen, Dreiergleichstand())).Should().Equal((1, 1, 2));
    }

    [Fact]
    public void NachDemErstenErgebnis_FolgtDieNaechsteGrenze()
    {
        var rahmen = _titelUndAbstieg with { Zonen = [Abstieg(3)] };

        var stand = Stand(rahmen, [.. Dreiergleichstand(), Entscheidungsspiel(1, 1, 2, 0, 1)]);

        stand.Tabelle.Select(e => e.Mannschaft.Id).Should().Equal(2, 1, 3);
        Paarungen(stand).Should().Equal((1, 2, 1), (2, 1, 3));
        stand.Soll()[0].Vorhanden.Should().NotBeNull("das gespielte Spiel bleibt");
        stand.Soll()[1].Vorhanden.Should().BeNull();
    }

    [Fact]
    public void BesteDritte_ErgebenKeineGrenze()
    {
        var rahmen = new Entscheidungsspielrahmen(
            [new(null, 1, 2, 5, "Achtelfinale", ZonenFarbe.Gruen),
             new(null, 3, 3, 5, "Achtelfinale", ZonenFarbe.Amber, AnzahlBeste: 2)],
            LigaOhneUebergang: false, [Regel(EntscheidungsspielAnlass.Qualifikation)]);

        rahmen.Grenzen(1, 4).Select(g => g.Platz).Should().Equal([2]);
    }
}
