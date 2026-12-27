using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary>Aktualisieren gleicht die Mannschafts-Einträge per Schlüssel ab (#729): verbleibende behalten ihre Id.</summary>
public class RanglisteServiceEintraegeTests
{
    private readonly TurnierverwaltungDbContext _context = new(
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private RanglisteService Service() =>
        new(new RanglisteRepository(_context), new RanglisteValidator(), new HostBenutzer(), NullLogger<RanglisteService>.Instance);

    private static readonly DateOnly _datum = new(2025, 7, 1);

    [Fact]
    public async Task Aktualisieren_BehaeltIdsVerbleibenderEintraege()
    {
        var rangliste = await Service().ErstellenAsync(new RanglisteErstellenEingabe("R", _datum, "",
            [new(1, 1, 10), new(2, 2, 8), new(3, 3, 5)]));
        var idVon1 = _context.RanglistenEintraege.Single(e => e.MannschaftId == 1).Id;
        var idVon3 = _context.RanglistenEintraege.Single(e => e.MannschaftId == 3).Id;

        await Service().AktualisierenAsync(rangliste.Id, new RanglisteAktualisierenEingabe("R", _datum, "",
            [new(3, 1, 12), new(1, 2, 9), new(4, 3, null)]));

        var eintraege = _context.RanglistenEintraege.Where(e => e.RanglisteId == rangliste.Id).ToList();
        eintraege.Select(e => e.MannschaftId).Should().BeEquivalentTo([1, 3, 4]);
        eintraege.Single(e => e.MannschaftId == 1).Id.Should().Be(idVon1);
        eintraege.Single(e => e.MannschaftId == 3).Id.Should().Be(idVon3);
        eintraege.Single(e => e.MannschaftId == 3).Punkte.Should().Be(12);
        eintraege.Single(e => e.MannschaftId == 4).Rang.Should().Be(3);
    }
}
