using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>#511 (K6): hält die vier Zahlen des Turnierfortschritts fest, bevor die Berechnung in einen eigenen
/// Dienst wandert.</summary>
public class TurnierFortschrittTests
{
    private static async Task<TurnierFortschritt> FortschrittAsync(Action<TurnierverwaltungDbContext> befuellen, int? rundeId = null)
    {
        using var ctx = new TurnierverwaltungDbContext(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "T", SaisonOderJahr = "2026", Status = TurnierStatus.Laufend });
        befuellen(ctx);
        await ctx.SaveChangesAsync();

        var service = new TurnierFortschrittService(new TurnierRundeRepository(ctx), new SpielRepository(ctx));
        return await service.FortschrittAbrufenAsync(1, rundeId);
    }

    private static TurnierRunde Runde(int id) =>
        new() { Id = id, TurnierInstanzId = 1, Name = $"R{id}", Reihenfolge = id, Rundenart = Rundenart.Liga };

    private static Spiel Spiel(int nr, int rundeId, SpielStatus status) =>
        new() { TurnierInstanzId = 1, TurnierRundeId = rundeId, Spielnummer = nr, Status = status };

    [Fact]
    public async Task Fortschritt_ZaehltAbgeschlosseneRundenUndSpiele()
    {
        var f = await FortschrittAsync(ctx =>
        {
            ctx.TurnierRunden.AddRange(Runde(1), Runde(2), Runde(3));
            ctx.Spiele.AddRange(
                Spiel(1, 1, SpielStatus.Abgeschlossen), Spiel(2, 1, SpielStatus.Abgeschlossen), // Runde 1 fertig
                Spiel(3, 2, SpielStatus.Abgeschlossen), Spiel(4, 2, SpielStatus.Geplant));       // Runde 2 teilweise
            // Runde 3 ohne Spiele
        });

        f.Should().Be(new TurnierFortschritt(RundenAbgeschlossen: 1, RundenGesamt: 3, SpieleGespielt: 3, SpieleGesamt: 4));
    }

    [Theory] // #660, K5
    [InlineData(1, 12, 7)]
    [InlineData(2, 9, 8)]
    [InlineData(3, null, null)]
    [InlineData(4, null, null)] // ein Spiel aus dem Bestand: Die Erzeugung der Runde ist unbekannt
    public async Task Fortschritt_NenntDasErsteErzeugteSpielDerRunde(int rundeId, int? stunde, int? nummer)
    {
        static DateTime Um(int stunde) => new(2026, 12, 31, stunde, 0, 0, DateTimeKind.Utc);
        static Spiel Erzeugt(int nr, int runde, int stunde, int von)
        {
            var spiel = Spiel(nr, runde, SpielStatus.Geplant);
            (spiel.AngelegtAm, spiel.AngelegtVonNummer) = (Um(stunde), von);
            return spiel;
        }

        var f = await FortschrittAsync(ctx =>
        {
            ctx.TurnierRunden.AddRange(Runde(1), Runde(2), Runde(3), Runde(4));
            ctx.Spiele.AddRange(Erzeugt(1, 1, 14, 6), Erzeugt(2, 1, 12, 7), Erzeugt(3, 2, 9, 8), Spiel(4, 3, SpielStatus.Geplant));
            ctx.Spiele.AddRange(Spiel(5, 4, SpielStatus.Geplant), Erzeugt(6, 4, 15, 8));
        }, rundeId);

        f.ErzeugtAm.Should().Be(stunde is { } s ? Um(s) : null);
        f.ErzeugtVonNummer.Should().Be(nummer);
    }

    [Fact]
    public async Task Fortschritt_EineRundeOhneSpieleGiltNichtAlsAbgeschlossen()
    {
        var f = await FortschrittAsync(ctx => ctx.TurnierRunden.Add(Runde(1)));

        f.Should().Be(new TurnierFortschritt(0, 1, 0, 0));
    }

    [Fact]
    public async Task Fortschritt_TeilweiseGespielteRundeGiltNichtAlsAbgeschlossen()
    {
        var f = await FortschrittAsync(ctx =>
        {
            ctx.TurnierRunden.Add(Runde(1));
            ctx.Spiele.AddRange(Spiel(1, 1, SpielStatus.Abgeschlossen), Spiel(2, 1, SpielStatus.Geplant));
        });

        f.RundenAbgeschlossen.Should().Be(0);
        f.SpieleGespielt.Should().Be(1);
    }
}
