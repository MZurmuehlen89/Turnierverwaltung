using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary><c>RanglisteRepository.MeisterJeLandAsync</c> (#577, Testlücke #731): Meister je Land in der Reihenfolge der
/// Länder-Rangliste.</summary>
public class RanglisteRepositoryMeisterTests
{
    private const int LAENDER_RANGLISTE = 10;
    private const int LIGA_ENGLAND = 11;
    private const int LIGA_ITALIEN = 12;

    private readonly TurnierverwaltungDbContext _context = new(
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private RanglisteRepository Repository() => new(_context);

    private static Mannschaft Verein(int id, int landId) =>
        new() { Id = id, Name = $"Verein {id}", Kurzname = $"V{id}", LandId = landId, Mannschaftsart = Mannschaftsart.Verein };

    private static Land Land(int id, int? ligaRangliste) =>
        new() { Id = id, Name = $"Land {id}", Kurzname = $"L{id}", FifaCode = $"L{id}", RanglisteId = ligaRangliste };

    private static RanglistenEintrag Platz(int rangliste, int mannschaft, int rang) =>
        new() { RanglisteId = rangliste, MannschaftId = mannschaft, Rang = rang };

    private void Anlegen(int[] laenderReihenfolge, Land[] laender, Mannschaft[] vereine, RanglistenEintrag[] ligaEintraege)
    {
        _context.Ranglisten.AddRange(
            new Rangliste { Id = LAENDER_RANGLISTE, Name = "Länder", Art = RanglistenArt.Laender },
            new Rangliste { Id = LIGA_ENGLAND, Name = "England" },
            new Rangliste { Id = LIGA_ITALIEN, Name = "Italien" });
        _context.Laender.AddRange(laender);
        _context.Mannschaften.AddRange(vereine);
        _context.RanglistenEintraege.AddRange(ligaEintraege);
        int rang = 1;
        foreach (var landId in laenderReihenfolge)
            _context.LandRanglistenEintraege.Add(new LandRanglistenEintrag { RanglisteId = LAENDER_RANGLISTE, LandId = landId, Rang = rang++ });
        _context.SaveChanges();
    }

    [Fact]
    public async Task LiefertDenMeisterJeLandInDerReihenfolgeDerLaenderRangliste()
    {
        // Länder-Rangliste: Italien (2) vor England (1) — die Ergebnisliste folgt ihr, nicht den Ids.
        Anlegen([2, 1], [Land(1, LIGA_ENGLAND), Land(2, LIGA_ITALIEN)],
            [Verein(101, 1), Verein(102, 1), Verein(201, 2), Verein(202, 2)],
            [Platz(LIGA_ENGLAND, 102, 2), Platz(LIGA_ENGLAND, 101, 1), Platz(LIGA_ITALIEN, 202, 2), Platz(LIGA_ITALIEN, 201, 1)]);

        var meister = await Repository().MeisterJeLandAsync(LAENDER_RANGLISTE);

        meister.Should().Equal(201, 101);
    }

    [Fact]
    public async Task LandOhneLigaRangliste_ErgibtNull_UndBehaeltSeinenPlatz()
    {
        Anlegen([1, 2, 3], [Land(1, LIGA_ENGLAND), Land(2, null), Land(3, LIGA_ITALIEN)],
            [Verein(101, 1), Verein(301, 3)],
            [Platz(LIGA_ENGLAND, 101, 1), Platz(LIGA_ITALIEN, 301, 1)]);

        var meister = await Repository().MeisterJeLandAsync(LAENDER_RANGLISTE);

        meister.Should().Equal(101, null, 301);
    }

    [Fact]
    public async Task LeereLigaRangliste_ErgibtNull()
    {
        Anlegen([1], [Land(1, LIGA_ENGLAND)], [], []);

        (await Repository().MeisterJeLandAsync(LAENDER_RANGLISTE)).Should().Equal((int?)null);
    }

    [Fact]
    public async Task MeisterKommtNurAusVereinenDesLandes()
    {
        // Ein walisischer Klub führt die englische Pyramide an: Meister Englands ist der beste englische Verein.
        Anlegen([1], [Land(1, LIGA_ENGLAND), Land(9, null)],
            [Verein(101, 1), Verein(901, 9)],
            [Platz(LIGA_ENGLAND, 901, 1), Platz(LIGA_ENGLAND, 101, 2)]);

        (await Repository().MeisterJeLandAsync(LAENDER_RANGLISTE)).Should().Equal(101);
    }
}
