using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Tabelle;
using Fussballturnierverwaltung.Tests.Zufall;
using static Fussballturnierverwaltung.Tests.Spielplan.EntscheidungsspielLiga;

namespace Fussballturnierverwaltung.Tests.Simulation;

/// <summary>#484: Ein Entscheidungsspiel hat keinen Spieltag und gehört zu keiner Rundenhälfte.</summary>
public class EntscheidungsspielEinordnungTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void DynamischeTeamstaerke_EntscheidungsspielFolgtAufAlleSpieltage()
    {
        var runde = new TurnierRunde { Reihenfolge = 1, Rundenart = Rundenart.Liga };
        var regulaer = Spiel(EntscheidungsspielTestdaten.Spiel(1, 2, heimTore: 9, auswaertsTore: 0), id: 1, spieltag: 1);
        var entscheidung = Spiel(EntscheidungsspielTestdaten.Entscheidungsspiel(1, 1, 2), id: 2, spieltag: null);
        var verlauf = new DynamischeTeamstaerkeVerlauf(TurnierKategorie.Weltmeisterschaft, [], [regulaer]);

        var form = verlauf.Anwenden(new Turnierform(0, 0), entscheidung);

        form.Heim.Should().BeGreaterThan(0, "Team 1 hat am 1. Spieltag hoch gewonnen");
        form.Gast.Should().BeLessThan(0);

        Spiel Spiel(Spiel spiel, int id, int? spieltag)
        {
            (spiel.Id, spiel.Spielnummer, spiel.Spieltag, spiel.TurnierRunde) = (id, id, spieltag, runde);
            return spiel;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RundenhaelfteSimulieren_LaesstEntscheidungsspieleAus(bool istRueckrunde)
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.HinUndRueckspiel);
        await new SpielplanDienste(ctx).Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        var simuliert = await SimulationsDienste.Service(ctx, TestZufall.Folge())
            .RundenHaelfteSimulierenAsync(RUNDE, istRueckrunde, seed: 484, ct: Ct);

        simuliert.Should().Be(0);
        Entscheidungsspiele(ctx).Should().HaveCount(2).And.OnlyContain(s => s.Ergebnis == null);
    }
}
