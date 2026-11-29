using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>Titelverteidiger als Liste (#577, Testlücke #731): Schlüssel-Diff beim Speichern und Aufräumen beim
/// Löschen einer Mannschaft.</summary>
public class TitelverteidigerRepositoryTests
{
    private const int INSTANZ = 1;

    private readonly TurnierverwaltungDbContext _context = new(
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    public TitelverteidigerRepositoryTests()
    {
        _context.TurnierInstanzen.AddRange(
            new TurnierInstanz { Id = INSTANZ, Name = "A" },
            new TurnierInstanz { Id = 2, Name = "B" });
        for (int id = 1; id <= 4; id++)
            _context.Mannschaften.Add(new Mannschaft { Id = id, Name = $"M{id}", Kurzname = $"M{id}", Mannschaftsart = Mannschaftsart.Verein });
        _context.SaveChanges();
    }

    private List<int> Titelverteidiger(int instanz) =>
        [.. _context.TurnierTitelverteidiger.AsNoTracking().Where(t => t.TurnierInstanzId == instanz).Select(t => t.MannschaftId).OrderBy(i => i)];

    [Fact]
    public async Task Ersetzen_FuegtNeueHinzuUndEntferntWeggefallene()
    {
        var repository = new TurnierInstanzRepository(_context);
        await repository.TitelverteidigerErsetzenAsync(INSTANZ, [1, 2]);

        await repository.TitelverteidigerErsetzenAsync(INSTANZ, [2, 3]);

        Titelverteidiger(INSTANZ).Should().Equal(2, 3);
    }

    [Fact]
    public async Task Ersetzen_LaesstBestehendeZeilenUnveraendert_UndIgnoriertDoppelte()
    {
        var repository = new TurnierInstanzRepository(_context);
        await repository.TitelverteidigerErsetzenAsync(INSTANZ, [1]);
        int idVorher = _context.TurnierTitelverteidiger.Single().Id;

        await repository.TitelverteidigerErsetzenAsync(INSTANZ, [1, 4, 4]);

        Titelverteidiger(INSTANZ).Should().Equal(1, 4);
        _context.TurnierTitelverteidiger.Single(t => t.MannschaftId == 1).Id.Should().Be(idVorher);
    }

    [Fact]
    public async Task Ersetzen_MitLeererListe_EntferntAlle_ArbeitetNurAmEigenenTurnier()
    {
        var repository = new TurnierInstanzRepository(_context);
        await repository.TitelverteidigerErsetzenAsync(INSTANZ, [1, 2]);
        await repository.TitelverteidigerErsetzenAsync(2, [1]);

        await repository.TitelverteidigerErsetzenAsync(INSTANZ, []);

        Titelverteidiger(INSTANZ).Should().BeEmpty();
        Titelverteidiger(2).Should().Equal(1);
    }

    [Fact]
    public async Task MannschaftLoeschen_EntferntIhreTitelverteidigerEintraege_AllerTurniere()
    {
        var turniere = new TurnierInstanzRepository(_context);
        await turniere.TitelverteidigerErsetzenAsync(INSTANZ, [1, 2]);
        await turniere.TitelverteidigerErsetzenAsync(2, [1, 3]);
        var mannschaft = await _context.Mannschaften.SingleAsync(m => m.Id == 1);

        await new MannschaftRepository(_context).LoeschenAsync(mannschaft);

        _context.Mannschaften.Should().NotContain(m => m.Id == 1);
        Titelverteidiger(INSTANZ).Should().Equal(2);
        Titelverteidiger(2).Should().Equal(3);
    }
}
