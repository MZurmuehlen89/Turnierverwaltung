using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Zufall;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Eine Liga mit Hin- und Rückrunde (18 Teams wie die Vorlage „Bundesliga“, #560) vom Spielplan bis zur
/// Tabelle, und die Ebenen der Menüs „Simulieren“ und „Zurücksetzen“ gegen die Dienste, die sie ausführen (#534).
/// Vorher prüften das zwei GUI-Tests über den Bildschirm (#773, Hebel 4 aus #732).</summary>
public class LigaSaisonTests
{
    private const int TEAMS = 18;
    private const int SPIELTAGE = 2 * (TEAMS - 1);
    private const int SPIELE_JE_SPIELTAG = TEAMS / 2;
    private const int SPIELE_JE_HALBSERIE = SPIELE_JE_SPIELTAG * SPIELTAGE / 2;
    private const int RUNDE = 1;

    private static async Task<TurnierverwaltungDbContext> LigaAnlegenAsync()
    {
        var ctx = SimulationsDienste.NeuerContext();
        SimulationsServiceTests.GrunddatenAnlegen(ctx, TEAMS);
        ctx.PunkteRegeln.Add(new PunkteRegel
            { Id = 1, RegelwerkId = 1, PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 });
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = RUNDE, TurnierInstanzId = 1, Name = "Saison", Reihenfolge = 1, Rundenart = Rundenart.Liga,
            EingangsMannschaftsanzahl = TEAMS, AusgangsMannschaftsanzahl = TEAMS, RegelwerkId = 1, MitRueckspiel = true
        });
        await ctx.SaveChangesAsync();

        var ergebnisse = Enumerable.Range(1, TEAMS)
            .Select(id => new AuslosungsErgebnis { PaarungsNummer = id, HeimMannschaftId = id }).ToList();
        await new SpielplanDienste(ctx).Spielplan.GenerierenAusAuslosungAsync(RUNDE, ergebnisse);
        return ctx;
    }

    private static Task<List<Spiel>> SpieleLadenAsync(TurnierverwaltungDbContext ctx) =>
        ctx.Spiele.AsNoTracking().Include(s => s.Ergebnis).OrderBy(s => s.Spielnummer).ToListAsync();

    // K1 (LigaTests.Saison_JederSpieltZweimalGegenJeden_MitWechselndemHeimrecht)
    [Fact]
    public async Task Saison_JederSpieltZweimalGegenJeden_MitWechselndemHeimrecht_UndStimmigerTabelle()
    {
        await using var ctx = await LigaAnlegenAsync();

        await SimulationsDienste.Service(ctx, TestZufall.Folge()).RundeSimulierenAsync(RUNDE, seed: 560);

        var spiele = await SpieleLadenAsync(ctx);
        var teams = Enumerable.Range(1, TEAMS).ToHashSet();
        spiele.Should().HaveCount(TEAMS * (TEAMS - 1)).And.OnlyContain(s => s.Ergebnis != null);
        SpielplanInvarianten.JedesPaarHinUndZurueck(spiele, TEAMS);
        SpielplanInvarianten.JedesTeamEinmalJeSpieltag(spiele, teams, SPIELTAGE);
        SpielplanInvarianten.HeimAuswaertsImWechsel(spiele, teams, hoechstensInFolge: 3);
        var tabelle = await new SpielplanDienste(ctx).TabellenService.TabelleBerechnenAsync(RUNDE);
        SpielplanInvarianten.TabelleStimmig(tabelle, teams.ToDictionary(t => t, _ => SPIELTAGE));
    }

    // K1 (SimulierenVariantenTests.Liga_SpieltagHinUndRueckrunde_TreffenNurIhreSpiele)
    [Fact]
    public async Task SpieltagHinrundeRueckrunde_SimulierenUndZuruecksetzen_TreffenNurIhreSpiele()
    {
        await using var ctx = await LigaAnlegenAsync();
        var sim = SimulationsDienste.Service(ctx, TestZufall.Folge());
        var ergebnisse = SimulationsDienste.ErgebnisService(ctx);

        (await sim.SpieltageSimulierenAsync(RUNDE, 1, seed: 1)).Should().Be(SPIELE_JE_SPIELTAG);
        await SpieltageSollten(ctx, gespielt: [1], offen: [2]);

        (await sim.RundenHaelfteSimulierenAsync(RUNDE, istRueckrunde: false, seed: 2))
            .Should().Be(SPIELE_JE_HALBSERIE - SPIELE_JE_SPIELTAG);
        await SpieltageSollten(ctx, gespielt: [2, 17], offen: [18]);

        await ergebnisse.MehrereErgebnisseLoeschenAsync(await SpielIdsAsync(ctx, spieltag: 1));
        await SpieltageSollten(ctx, gespielt: [2], offen: [1]);

        (await sim.RundenHaelfteSimulierenAsync(RUNDE, istRueckrunde: true, seed: 3)).Should().Be(SPIELE_JE_HALBSERIE);
        await SpieltageSollten(ctx, gespielt: [18, 34], offen: [1]);

        var hinrunde = (await SpieleLadenAsync(ctx)).Where(s => !s.IstRueckspiel && s.Ergebnis != null).Select(s => s.Id).ToList();
        hinrunde.Should().HaveCount(SPIELE_JE_HALBSERIE - SPIELE_JE_SPIELTAG);
        await ergebnisse.MehrereErgebnisseLoeschenAsync(hinrunde);
        await SpieltageSollten(ctx, gespielt: [18, 34], offen: [1, 2, 17]);
        (await SpieleLadenAsync(ctx)).Count(s => s.Ergebnis != null).Should().Be(SPIELE_JE_HALBSERIE);
    }

    private static async Task<List<int>> SpielIdsAsync(TurnierverwaltungDbContext ctx, int spieltag) =>
        [.. (await SpieleLadenAsync(ctx)).Where(s => s.Spieltag == spieltag).Select(s => s.Id)];

    private static async Task SpieltageSollten(TurnierverwaltungDbContext ctx, int[] gespielt, int[] offen)
    {
        var spiele = await SpieleLadenAsync(ctx);
        foreach (int spieltag in gespielt.Concat(offen))
            spiele.Where(s => s.Spieltag == spieltag).Should().HaveCount(SPIELE_JE_SPIELTAG)
                .And.OnlyContain(s => (s.Ergebnis != null) == gespielt.Contains(spieltag),
                    "Spieltag {0} ist {1}", spieltag, gespielt.Contains(spieltag) ? "gespielt" : "offen");
    }
}
