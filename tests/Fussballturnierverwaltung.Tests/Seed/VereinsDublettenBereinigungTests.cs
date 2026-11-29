using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>#592: „ASFAR Rabat“ ist derselbe Verein wie „FAR Rabat“ und steht nicht mehr im Seed; bestehende
/// Datenbanken werden bereinigt, solange der Verein unverändert und unverwendet ist.</summary>
public sealed class VereinsDublettenBereinigungTests
{
    private static TurnierverwaltungDbContext NeuerKontext() =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static async Task<Mannschaft> AlsAltbestandAnlegen(TurnierverwaltungDbContext ctx, Action<Mannschaft>? aendern = null)
    {
        var marokko = await ctx.Laender.SingleAsync(l => l.FifaCode == "MAR");
        var verein = new Mannschaft
        {
            Name = "ASFAR Rabat", Kurzname = "ASF", Mannschaftsart = Mannschaftsart.Verein, LandId = marokko.Id,
            OffensivRating = 62, MittelfeldRating = 61, DefensivRating = 61, Heimstaerke = 65, Auswaertsstaerke = 56
        };
        aendern?.Invoke(verein);
        ctx.Mannschaften.Add(verein);
        await ctx.SaveChangesAsync();
        return verein;
    }

    private static async Task<TurnierverwaltungDbContext> BestandsdatenbankAsync()
    {
        var ctx = NeuerKontext();
        await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();
        return ctx;
    }

    [Fact]
    public async Task K1_Seed_FarRabatEinmal_KeinAsfarRabat()
    {
        await using var ctx = await BestandsdatenbankAsync();

        var marokkaner = await ctx.Mannschaften.Where(m => m.Land.FifaCode == "MAR").Select(m => m.Name).ToListAsync();
        marokkaner.Count(n => n == "FAR Rabat").Should().Be(1);
        marokkaner.Should().NotContain("ASFAR Rabat");
    }

    [Fact]
    public async Task K2_UnveraenderterUnverwendeterAltbestand_WirdGeloescht()
    {
        await using var ctx = await BestandsdatenbankAsync();
        await AlsAltbestandAnlegen(ctx);

        var protokoll = await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();

        (await ctx.Mannschaften.AnyAsync(m => m.Name == "ASFAR Rabat")).Should().BeFalse();
        (await ctx.Mannschaften.AnyAsync(m => m.Name == "FAR Rabat")).Should().BeTrue();
        protokoll.Should().ContainSingle(p => p.Text == "doppelte Vereine entfernt." && p.Anzahl == 1);
    }

    [Fact]
    public async Task K3_VerwendeterVerein_BleibtStehen()
    {
        await using var ctx = await BestandsdatenbankAsync();
        var verein = await AlsAltbestandAnlegen(ctx);
        var far = await ctx.Mannschaften.SingleAsync(m => m.Name == "FAR Rabat");
        ctx.Spiele.Add(new Spiel { HeimMannschaftId = verein.Id, AuswaertsMannschaftId = far.Id });
        await ctx.SaveChangesAsync();

        await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();

        (await ctx.Mannschaften.AnyAsync(m => m.Id == verein.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task K4_VomNutzerGeaenderterVerein_BleibtStehen()
    {
        await using var ctx = await BestandsdatenbankAsync();
        var geaendert = await AlsAltbestandAnlegen(ctx, m => m.OffensivRating = 70);

        await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync();

        (await ctx.Mannschaften.AnyAsync(m => m.Id == geaendert.Id)).Should().BeTrue();
    }

    [Fact]
    public void Entfernte_StehenNichtMehrImSeed()
    {
        var laender = new Dictionary<string, int> { ["MAR"] = 1 };
        var namen = VereinsmannschaftenSeedDaten.Erstellen(laender).Select(m => m.Name).ToHashSet();

        VereinsDublettenBereinigung.Entfernte.Select(e => e.Name).Should().NotIntersectWith(namen);
    }
}
