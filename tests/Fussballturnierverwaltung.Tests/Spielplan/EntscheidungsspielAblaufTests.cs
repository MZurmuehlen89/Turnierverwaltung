using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Zufall;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.EntscheidungsspielLiga;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484 K6/K8: Bis zum Entscheidungsspiel bleibt der Platz offen; die Simulation spielt es mit.</summary>
public class EntscheidungsspielAblaufTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OffenesEntscheidungsspiel_FolgerundeBehaeltDenPlatzhalter_BisZumErgebnis()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = 2, TurnierInstanzId = INSTANZ, Name = "Finale", Rundenart = Rundenart.Finale, Reihenfolge = 2
        });
        ctx.Spiele.Add(new Spiel
        {
            Id = 20, TurnierInstanzId = INSTANZ, TurnierRundeId = 2, Spielnummer = 20,
            HeimPlatzhalterName = "Platz 1 (Liga)", AuswaertsPlatzhalterName = "Platz 3 (Liga)"
        });
        ctx.SaveChanges();
        var dienste = new SpielplanDienste(ctx);
        await dienste.Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        await dienste.Aufloesung.AlleRundenAufloesenAsync(INSTANZ, Ct);

        var finale = ctx.Spiele.Single(s => s.Id == 20);
        finale.HeimMannschaftId.Should().BeNull("Platz 1 hängt am Entscheidungsspiel");
        finale.AuswaertsMannschaftId.Should().NotBeNull("Platz 3 ist davon nicht berührt");

        ErgebnisSetzen(ctx, Entscheidungsspiele(ctx)[0].Id, 2, 0);
        await dienste.Aufloesung.AlleRundenAufloesenAsync(INSTANZ, Ct);

        finale.HeimMannschaftId.Should().Be(Entscheidungsspiele(ctx)[0].HeimMannschaftId);
    }

    [Fact]
    public async Task OffenesEntscheidungsspiel_MeisterStehtNichtFest_UndDerHinweisNenntEs()
    {
        using var ctx = Aufbauen(EntscheidungsspielFormat.Einzelspiel);
        var dienste = new SpielplanDienste(ctx);
        await dienste.Entscheidungsspiele.AbgleichenAsync(INSTANZ, Ct);

        var tabelle = await dienste.TabellenService.LigaTabelleMitSicherheitBerechnenAsync(RUNDE, Ct);
        var ausgang = TurnierausgangBerechnung.AusTabelle(
            ctx.TurnierRunden.Single(), tabelle, [.. ctx.Spiele.Include(s => s.Ergebnis)]);

        ausgang.Sieger.Should().BeNull();
        TurnierausgangText.Hinweis(ausgang).Should().Be("Noch offen – ein Entscheidungsspiel um Platz 1 steht aus.");
    }

    [Theory]
    [InlineData(EntscheidungsspielFormat.Einzelspiel, 1)]
    [InlineData(EntscheidungsspielFormat.HinUndRueckspiel, 2)]
    public async Task RundeSimulieren_SpieltDasEntstandeneEntscheidungsspielMit(EntscheidungsspielFormat format, int spiele)
    {
        using var ctx = MitOffenemSpiel(format);

        var simuliert = await SimulationsDienste.Service(ctx, TestZufall.Folge()).RundeSimulierenAsync(RUNDE, seed: 484, ct: Ct);

        simuliert.Should().Be(1 + spiele);
        Entscheidungsspiele(ctx).Should().HaveCount(spiele).And.OnlyContain(s => s.Ergebnis != null);
    }

    [Fact]
    public async Task TurnierSimulieren_SpieltDasEntstandeneEntscheidungsspielMit()
    {
        using var ctx = MitOffenemSpiel(EntscheidungsspielFormat.Einzelspiel);

        await SimulationsDienste.Service(ctx, TestZufall.Folge())
            .TurnierSimulierenAsync(INSTANZ, SimulationsModus.SchnellSimulation, seed: 484, ct: Ct);

        Entscheidungsspiele(ctx).Should().ContainSingle().Which.Ergebnis!.SiegerMannschaftId.Should().NotBeNull();
    }

    // Spiel 6 (3 gegen 4) offen: sein Ergebnis ändert am Gleichstand vorn nichts.
    private static Infrastructure.Persistenz.TurnierverwaltungDbContext MitOffenemSpiel(EntscheidungsspielFormat format)
    {
        var ctx = Aufbauen(format, verfahren: [VerfahrenArt.Elfmeterschiessen]);
        ctx.SpielErgebnisse.Remove(ctx.SpielErgebnisse.Single(e => e.SpielId == 6));
        ctx.Spiele.Single(s => s.Id == 6).Status = SpielStatus.Geplant;
        ctx.SaveChanges();
        return ctx;
    }
}
