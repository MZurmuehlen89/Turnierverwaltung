using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Simulation;

/// <summary>Issue #708: Bestand mit K.-o.-Runde ohne Entscheidungsverfahren – die Simulation bricht vor dem ersten
/// gespeicherten Spiel ab (statt erst beim ersten Remis mitten im Lauf).</summary>
public class SimulationsServiceKoVorabpruefungTests
{
    /// <summary>Runde 1: Liga (simulierbar), Runde 2: K.-o. mit Regelwerk „Ohne“ ohne jedes Verfahren.</summary>
    private static void SetupAnlegen(TurnierverwaltungDbContext ctx)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Ohne Verfahren" });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Turnier" });
        ctx.TurnierRunden.Add(new TurnierRunde
            { Id = 1, TurnierInstanzId = 1, Name = "Liga", Reihenfolge = 1, Rundenart = Rundenart.Liga });
        ctx.TurnierRunden.Add(new TurnierRunde
            { Id = 2, TurnierInstanzId = 1, Name = "Halbfinale", Reihenfolge = 2, Rundenart = Rundenart.KoRunde, RegelwerkId = 1 });
        foreach (var id in new[] { 1, 2, 3, 4 })
            ctx.Mannschaften.Add(new Mannschaft
            {
                Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1,
                OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 100, Auswaertsstaerke = 100
            });
        ctx.Spiele.Add(new Spiel
        {
            Id = 1, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = 1, Spieltag = 1,
            HeimMannschaftId = 1, AuswaertsMannschaftId = 2, Status = SpielStatus.Geplant
        });
        ctx.Spiele.Add(new Spiel
        {
            Id = 2, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 2, Spieltag = 1,
            HeimMannschaftId = 3, AuswaertsMannschaftId = 4, Status = SpielStatus.Geplant
        });
        ctx.SaveChanges();
    }

    [Fact]
    public async Task TurnierSimulierenAsync_KoRundeOhneVerfahren_BrichtAbBevorEinSpielGespeichertWird()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        SetupAnlegen(ctx);
        var service = SimulationsDienste.Service(ctx, new Zufallsquelle());

        var act = () => service.TurnierSimulierenAsync(1, SimulationsModus.AusfuehrlicheSimulation, seed: 708);

        var ausnahme = await act.Should().ThrowAsync<ValidationException>();
        ausnahme.Which.Message.Should().Contain("Halbfinale").And.Contain("Ohne Verfahren");
        (await ctx.Spiele.Include(s => s.Ergebnis).AllAsync(s => s.Ergebnis == null)).Should().BeTrue();
        (await ctx.SimulationsLaeufe.AnyAsync()).Should().BeFalse("auch kein Lauf bleibt als Rest zurück");
    }

    [Fact]
    public async Task RundeSimulierenAsync_KoRundeOhneVerfahren_BrichtAbBevorEinSpielGespeichertWird()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        SetupAnlegen(ctx);
        var service = SimulationsDienste.Service(ctx, new Zufallsquelle());

        var act = () => service.RundeSimulierenAsync(2, seed: 708);

        await act.Should().ThrowAsync<ValidationException>();
        (await ctx.Spiele.Include(s => s.Ergebnis).AllAsync(s => s.Ergebnis == null)).Should().BeTrue();
    }

    [Fact]
    public async Task RundeSimulierenAsync_LigaRunde_BleibtUnberuehrt()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        SetupAnlegen(ctx);
        var service = SimulationsDienste.Service(ctx, new Zufallsquelle());

        (await service.RundeSimulierenAsync(1, seed: 708)).Should().Be(1);
    }

    [Fact]
    public async Task RundeSimulierenAsync_KoRundeMitVerfahrenImTurnierStandard_LaeuftDurch()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        SetupAnlegen(ctx);
        ctx.Regelwerke.Add(new Regelwerk { Id = 2, Name = "Mit Elfmeterschießen" });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 2, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        ctx.TurnierRunden.Single(r => r.Id == 2).RegelwerkId = null;
        ctx.TurnierInstanzen.Single().StandardRegelwerkId = 2;
        ctx.SaveChanges();
        var service = SimulationsDienste.Service(ctx, new Zufallsquelle());

        (await service.RundeSimulierenAsync(2, seed: 708)).Should().Be(1);
    }
}
