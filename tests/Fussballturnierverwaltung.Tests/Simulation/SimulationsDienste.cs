using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Simulation;

/// <summary>Baut einen <see cref="SimulationsService"/> mit demselben Objektgraphen wie in der App auf einer
/// eigenen InMemory-Datenbank auf.</summary>
internal static class SimulationsDienste
{
    public static TurnierverwaltungDbContext NeuerContext() =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    /// <summary>Der Ergebnis-Dienst der App (Ergebnisse setzen und zurücksetzen) auf demselben Kontext.</summary>
    public static SpielErgebnisService ErgebnisService(TurnierverwaltungDbContext ctx)
    {
        var dienste = new SpielplanDienste(ctx);
        return new SpielErgebnisService(
            new SpielRepository(ctx), new SpielErgebnisValidator(), dienste.Aufloesung, dienste.Kaskade,
            TestRechte.Host(), new Ablaufsperre(ctx), dienste.Entscheidungsspiele,
            NullLogger<SpielErgebnisService>.Instance);
    }

    public static SimulationsService Service(TurnierverwaltungDbContext ctx, Zufallsquelle zufallsquelle)
    {
        var spielRepo = new SpielRepository(ctx);
        var instanzRepo = new TurnierInstanzRepository(ctx);
        var ergebnisService = ErgebnisService(ctx);
        return new SimulationsService(
            spielRepo, instanzRepo, ergebnisService, new SimulationsLaufRepository(ctx),
            new TabellenbedarfQuelle(new TurnierRundeRepository(ctx), new UebergangsregelRepository(ctx), new RegelwerkRepository(ctx),
                new TabellenService(new TurnierRundeRepository(ctx), spielRepo, new RegelwerkRepository(ctx), new RanglisteRepository(ctx), new AuslosungRepository(ctx), new UebergangsregelRepository(ctx))),
            new KoRegelwerkPruefung(new RegelwerkRepository(ctx), new TurnierRundeRepository(ctx)),
            zufallsquelle, TestRechte.Host(), new Ablaufsperre(ctx), NullLogger<SimulationsService>.Instance);
    }
}
