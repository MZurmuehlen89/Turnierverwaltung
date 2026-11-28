using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>Seed der UEFA-Länderwertung (Issue #729): eine Länder-Rangliste, mindestens auf dem Seed-Stand, ohne Verweise.</summary>
public class LaenderwertungNachruestungTests
{
    private const string RANGLISTE = "UEFA-Länderwertung (Kassies)";
    private static readonly DateOnly SEED_STAND = new(2026, 11, 28);

    [Fact]
    public async Task LeereDatenbank_Rang1Bis55OhneLuecke_MitPunktenMitDreiNachkommastellen()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);

        await using var ctx = new TurnierverwaltungDbContext(optionen);
        var rangliste = await RanglisteLadenAsync(ctx);
        rangliste.Art.Should().Be(RanglistenArt.Laender);
        rangliste.Datum.Should().Be(SEED_STAND);
        rangliste.Eintraege.Should().BeEmpty();
        rangliste.LandEintraege.Select(e => e.Rang).Should().BeEquivalentTo(Enumerable.Range(1, 55));
        (await RangUndPunkteAsync(ctx, rangliste, "ENG")).Should().Be((1, 119.519m));
        (await RangUndPunkteAsync(ctx, rangliste, "BEL")).Should().Be((8, 62.250m));
        (await RangUndPunkteAsync(ctx, rangliste, "SMR")).Should().Be((55, 2.831m));
        (await ctx.Ranglisten.CountAsync(r => r.Name == RANGLISTE)).Should().Be(1);
    }

    [Fact]
    public async Task LeereDatenbank_KeinVerbandKeinLandKeineRundeVerweistDarauf()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);

        await using var ctx = new TurnierverwaltungDbContext(optionen);
        var id = (await RanglisteLadenAsync(ctx)).Id;
        (await ctx.Verbaende.AnyAsync(v => v.RanglisteId == id || v.VereinsRanglisteId == id)).Should().BeFalse();
        (await ctx.Laender.AnyAsync(l => l.RanglisteId == id)).Should().BeFalse();
        (await ctx.TurnierRunden.AnyAsync(r => r.StandardRanglisteId == id)).Should().BeFalse();
    }

    [Fact]
    public async Task ZweiterLauf_AendertNichts()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);

        var protokoll = await SeedLaufAsync(optionen);

        protokoll.Should().BeEmpty();
    }

    // Bestehende DB ohne Länderwertung: einmal nachgerüstet.
    [Fact]
    public async Task FehlendeRangliste_WirdEinmalNachgeruestet()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);
        await using (var ctx = new TurnierverwaltungDbContext(optionen))
        {
            ctx.Ranglisten.Remove(await RanglisteLadenAsync(ctx));
            await ctx.SaveChangesAsync();
        }

        var protokoll = await SeedLaufAsync(optionen);

        protokoll.Should().ContainSingle(p => p.Text.Contains("Länderwertung"));
        await using var pruef = new TurnierverwaltungDbContext(optionen);
        (await RanglisteLadenAsync(pruef)).LandEintraege.Should().HaveCount(55);
        (await SeedLaufAsync(optionen)).Should().BeEmpty();
    }

    [Fact]
    public async Task AeltereRangliste_WirdAufDenSeedStandGebracht_MitErhaltenenIds()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);
        int idEngland;
        await using (var ctx = new TurnierverwaltungDbContext(optionen))
        {
            var rangliste = await RanglisteLadenAsync(ctx);
            rangliste.Datum = SEED_STAND.AddMonths(-3);
            foreach (var e in rangliste.LandEintraege.Where(e => e.Rang > 10).ToList()) rangliste.LandEintraege.Remove(e);
            foreach (var e in rangliste.LandEintraege) { e.Rang = 11 - e.Rang; e.Punkte = 1m; }
            await ctx.SaveChangesAsync();
            idEngland = rangliste.LandEintraege.Single(e => e.Land.FifaCode == "ENG").Id;
        }

        await SeedLaufAsync(optionen);

        await using var pruef = new TurnierverwaltungDbContext(optionen);
        var neu = await RanglisteLadenAsync(pruef);
        neu.Datum.Should().Be(SEED_STAND);
        neu.LandEintraege.Should().HaveCount(55);
        neu.LandEintraege.Single(e => e.Land.FifaCode == "ENG").Id.Should().Be(idEngland);
        (await RangUndPunkteAsync(pruef, neu, "ENG")).Should().Be((1, 119.519m));
    }

    [Fact]
    public async Task NeuereRangliste_BleibtUnangetastet()
    {
        var optionen = NeueDatenbank();
        await SeedLaufAsync(optionen);
        await using (var ctx = new TurnierverwaltungDbContext(optionen))
        {
            var rangliste = await RanglisteLadenAsync(ctx);
            rangliste.Datum = SEED_STAND.AddDays(42);
            foreach (var e in rangliste.LandEintraege.Where(e => e.Rang > 20).ToList()) rangliste.LandEintraege.Remove(e);
            await ctx.SaveChangesAsync();
        }

        var protokoll = await SeedLaufAsync(optionen);

        protokoll.Should().BeEmpty();
        await using var pruef = new TurnierverwaltungDbContext(optionen);
        (await RanglisteLadenAsync(pruef)).LandEintraege.Should().HaveCount(20);
    }

    private static Task<Rangliste> RanglisteLadenAsync(TurnierverwaltungDbContext ctx) =>
        ctx.Ranglisten.Include(r => r.Eintraege).Include(r => r.LandEintraege).ThenInclude(e => e.Land)
            .SingleAsync(r => r.Name == RANGLISTE);

    private static Task<(int Rang, decimal? Punkte)> RangUndPunkteAsync(
        TurnierverwaltungDbContext ctx, Rangliste rangliste, string fifaCode)
    {
        var eintrag = rangliste.LandEintraege.Single(e => e.Land.FifaCode == fifaCode);
        return Task.FromResult((eintrag.Rang, eintrag.Punkte));
    }

    private static async Task<IReadOnlyList<SeedProtokollEintrag>> SeedLaufAsync(
        DbContextOptions<TurnierverwaltungDbContext> optionen)
    {
        await using var ctx = new TurnierverwaltungDbContext(optionen);
        return await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();
    }

    private static DbContextOptions<TurnierverwaltungDbContext> NeueDatenbank() =>
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
}
