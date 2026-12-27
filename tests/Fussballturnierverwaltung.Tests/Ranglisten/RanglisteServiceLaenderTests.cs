using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary>Länder-Ranglisten speichern, laden, abgleichen und aus Auswahllisten heraushalten (#729, K2/K4/K5).</summary>
public class RanglisteServiceLaenderTests
{
    private readonly TurnierverwaltungDbContext _context = new(
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private RanglisteService Service() =>
        new(new RanglisteRepository(_context), new RanglisteValidator(), new HostBenutzer(), NullLogger<RanglisteService>.Instance);

    private static readonly DateOnly _datum = new(2026, 11, 28);

    public RanglisteServiceLaenderTests()
    {
        _context.Laender.AddRange(
            new Land { Id = 1, Name = "England", Kurzname = "ENG", FifaCode = "ENG" },
            new Land { Id = 2, Name = "Italien", Kurzname = "ITA", FifaCode = "ITA" },
            new Land { Id = 3, Name = "Spanien", Kurzname = "ESP", FifaCode = "ESP" });
        _context.SaveChanges();
    }

    private Task<Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten.Rangliste> LaenderRanglisteAsync() =>
        Service().ErstellenAsync(new RanglisteErstellenEingabe("UEFA-Länderwertung", _datum, "Kassies", [],
            Art: RanglistenArt.Laender,
            LandEintraege: [new(1, 1, 119.519m), new(2, 2, 99.946m), new(3, 3, 97.046m)]));

    [Fact]
    public async Task Speichern_UndNeuLaden_BehaeltArtReihenfolgeUndPunkte()
    {
        var rangliste = await LaenderRanglisteAsync();
        _context.ChangeTracker.Clear();

        var geladen = (await Service().FindenNachIdAsync(rangliste.Id))!;

        geladen.Art.Should().Be(RanglistenArt.Laender);
        geladen.Eintraege.Should().BeEmpty();
        geladen.LandEintraege.Select(e => (e.LandId, e.Rang, e.Punkte))
            .Should().Equal((1, 1, 119.519m), (2, 2, 99.946m), (3, 3, 97.046m));
        geladen.AnzahlEintraege.Should().Be(3);
    }

    [Fact]
    public async Task LeereLaenderRangliste_IstErlaubt()
    {
        var rangliste = await Service().ErstellenAsync(
            new RanglisteErstellenEingabe("Leer", _datum, "", [], Art: RanglistenArt.Laender));

        (await Service().FindenNachIdAsync(rangliste.Id))!.Art.Should().Be(RanglistenArt.Laender);
    }

    [Fact]
    public async Task Aktualisieren_BehaeltIdsVerbleibenderLaender_UndGiltFuerGespeicherteArt()
    {
        var rangliste = await LaenderRanglisteAsync();
        var idEngland = _context.LandRanglistenEintraege.Single(e => e.LandId == 1).Id;

        await Service().AktualisierenAsync(rangliste.Id, new RanglisteAktualisierenEingabe("UEFA-Länderwertung", _datum, "",
            [], LandEintraege: [new(3, 1, 100m), new(1, 2, 90.5m)]));

        var eintraege = _context.LandRanglistenEintraege.Where(e => e.RanglisteId == rangliste.Id).ToList();
        eintraege.Select(e => e.LandId).Should().BeEquivalentTo([1, 3]);
        eintraege.Single(e => e.LandId == 1).Id.Should().Be(idEngland);
        eintraege.Single(e => e.LandId == 1).Punkte.Should().Be(90.5m);
        eintraege.Single(e => e.LandId == 3).Rang.Should().Be(1);
    }

    [Fact]
    public async Task Aktualisieren_MitMannschaftsEintraegenBeiLaenderRangliste_WirftValidationException()
    {
        var rangliste = await LaenderRanglisteAsync();

        var aktion = () => Service().AktualisierenAsync(rangliste.Id, new RanglisteAktualisierenEingabe("X", _datum, "",
            [new(1, 1, 5)]));

        await aktion.Should().ThrowAsync<ValidationException>();
    }

    // K5: Auswahllisten bieten nur Mannschafts-Ranglisten an.
    [Fact]
    public async Task Auswahllisten_EnthaltenNurMannschaftsRanglisten()
    {
        await LaenderRanglisteAsync();
        var mannschaften = await Service().ErstellenAsync(new RanglisteErstellenEingabe("FIFA", _datum, "", []));

        (await Service().MannschaftsRanglistenOhneEintraegeAbrufenAsync()).Select(r => r.Id)
            .Should().Equal(mannschaften.Id);
        (await Service().MannschaftsRanglistenAbrufenAsync()).Select(r => r.Id).Should().Equal(mannschaften.Id);
        (await Service().AlleAbrufenAsync()).Should().HaveCount(2);
    }
}
