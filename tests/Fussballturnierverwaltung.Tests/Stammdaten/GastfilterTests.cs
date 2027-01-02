using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Stammdaten;

/// <summary>Turnierfilter mit Gastverbänden (#373, K1): Neben dem Verbandsfilter sind die Verbände mit Quote dieses
/// Turniers zugelassen.</summary>
public class GastfilterTests
{
    private const int TURNIER = 7;
    private const int CONMEBOL = 1;
    private const int CONCACAF = 2;
    private const int AFC = 3;
    private const int FIFA = 4;
    private const int BRASILIEN = 11;
    private const int USA = 12;
    private const int JAPAN = 13;

    [Theory]
    [InlineData(CONMEBOL, null, true, new[] { "Brasilien", "USA" })]     // Gastquote CONCACAF
    [InlineData(CONMEBOL, null, false, new[] { "Brasilien" })]           // ohne Gastquote nur der eigene Verband
    [InlineData(FIFA, null, true, new[] { "Brasilien", "Japan", "USA" })]
    [InlineData(null, null, true, new[] { "Brasilien", "Japan", "USA" })]
    [InlineData(CONMEBOL, BRASILIEN, true, new[] { "Brasilien" })]
    public async Task AlleNachTurnierfilter_LaesstGastverbaendeZu(int? verbandId, int? landId, bool mitGastquote, string[] erwartet)
    {
        await using var kontext = await KontextAsync(mitGastquote);

        var teams = await new MannschaftRepository(kontext).AlleNachTurnierfilterAsync(
            verbandId, landId, MannschaftsartFilter.Alle, TURNIER, TestContext.Current.CancellationToken);

        teams.Select(m => m.Name).Should().Equal(erwartet);
    }

    private static async Task<TurnierverwaltungDbContext> KontextAsync(bool mitGastquote)
    {
        var kontext = new TurnierverwaltungDbContext(
            new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        kontext.AddRange(
            new Verband { Id = CONMEBOL, Name = "CONMEBOL", Kurzname = "CONMEBOL" },
            new Verband { Id = CONCACAF, Name = "CONCACAF", Kurzname = "CONCACAF" },
            new Verband { Id = AFC, Name = "AFC", Kurzname = "AFC" },
            new Verband { Id = FIFA, Name = "FIFA", Kurzname = "FIFA" });
        foreach (var (id, name, verband) in new[] { (BRASILIEN, "Brasilien", CONMEBOL), (USA, "USA", CONCACAF), (JAPAN, "Japan", AFC) })
        {
            kontext.Add(new Land { Id = id, Name = name, FifaCode = name[..3].ToUpperInvariant(), VerbandId = verband });
            kontext.Add(new Mannschaft { Name = name, Kurzname = name[..3].ToUpperInvariant(), LandId = id });
        }
        if (mitGastquote) kontext.Add(new VerbandsQuote { TurnierInstanzId = TURNIER, VerbandId = CONCACAF, Anzahl = 6 });
        // Die Quote eines anderen Turniers lässt niemanden zu.
        kontext.Add(new VerbandsQuote { TurnierInstanzId = TURNIER + 1, VerbandId = AFC, Anzahl = 2 });
        await kontext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return kontext;
    }
}
