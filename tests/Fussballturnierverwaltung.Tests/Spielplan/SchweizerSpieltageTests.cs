using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Zufall;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Spielplan.SpielplanTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Schweizer System (#561) mit 8 Teams und 3 Spieltagen, Spieltag für Spieltag simuliert und aus der
/// Tabelle weitergeführt – vorher ein GUI-Test (#773). Geprüft werden Invarianten, keine festen Werte.</summary>
public class SchweizerSpieltageTests
{
    private const int TEAMS = 8;
    private const int SPIELTAGE = 3;

    [Fact]
    public async Task Spieltage_FolgenDerTabelle_OhneWiederholtePaarung()
    {
        await using var ctx = SimulationsDienste.NeuerContext();
        SchweizerSystemGrundSetupAnlegen(ctx, out int rundeId);
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Turnier" });
        ctx.PunkteRegeln.Add(new PunkteRegel
            { Id = 1, RegelwerkId = 1, PunkteFuerSieg = 3, PunkteFuerUnentschieden = 1, PunkteFuerNiederlage = 0 });
        ctx.TurnierRunden.Single().EingangsMannschaftsanzahl = TEAMS;
        ctx.TurnierRunden.Single().AusgangsMannschaftsanzahl = TEAMS;
        foreach (var team in ctx.Mannschaften.ToList())
            Staerken(team);
        for (int id = 5; id <= TEAMS; id++)
        {
            var team = new Mannschaft { Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1 };
            Staerken(team);
            ctx.Mannschaften.Add(team);
        }
        await ctx.SaveChangesAsync();

        var auslosung = await SchweizerAuslosungAnlegen(ctx, rundeId, (1, 2), (3, 4), (5, 6), (7, 8));
        var dienste = new SpielplanDienste(ctx);
        var sim = SimulationsDienste.Service(ctx, TestZufall.Folge());
        await dienste.Spielplan.GenerierenAusAuslosungAsync(rundeId, [.. auslosung.Ergebnisse]);

        // Tabelle vor dem Generieren von Spieltag 2 bzw. 3 = Stand nach dem Vortag
        var tabelleVorSpieltag = new Dictionary<int, List<int>>();
        for (int spieltag = 1; spieltag <= SPIELTAGE; spieltag++)
        {
            if (spieltag > 1)
            {
                tabelleVorSpieltag[spieltag] =
                    [.. (await dienste.TabellenService.TabelleBerechnenAsync(rundeId)).Select(e => e.Mannschaft.Id)];
                await dienste.Schweizer.NaechsteRundeGenerierenAsync(rundeId);
            }
            (await sim.RundeSimulierenAsync(rundeId, seed: spieltag)).Should().Be(TEAMS / 2);
        }

        var spiele = await ctx.Spiele.AsNoTracking().Include(s => s.Ergebnis).OrderBy(s => s.Spielnummer).ToListAsync();
        var teams = Enumerable.Range(1, TEAMS).ToHashSet();
        spiele.Should().HaveCount(SPIELTAGE * TEAMS / 2).And.OnlyContain(s => s.Ergebnis != null);
        SpielplanInvarianten.JedesTeamEinmalJeSpieltag(spiele, teams, SPIELTAGE);
        SpielplanInvarianten.KeinePaarungWiederholt(spiele);
        foreach (var (spieltag, tabelle) in tabelleVorSpieltag)
            TabellenfuehrerTrifftBestplatziertenNeuenGegner(spiele, spieltag, tabelle, teams);
    }

    private static void Staerken(Mannschaft team)
    {
        team.OffensivRating = team.MittelfeldRating = team.DefensivRating = 70;
        team.Heimstaerke = team.Auswaertsstaerke = 100;
    }

    /// <summary>Die Folgerunde entsteht aus der Tabelle: Der Generator paart den Tabellenführer mit dem
    /// bestplatzierten Team, gegen das er noch nicht gespielt hat – sofern sich der Rest dann noch paaren lässt. Bei
    /// 8 Teams bis Spieltag 3 geht das immer: Je Team gibt es höchstens zwei frühere Gegner, unter den übrigen sechs
    /// bleiben jedem also mindestens drei mögliche Partner (Satz von Dirac). Bewusst nicht die ganze Paarung
    /// nachgebaut: das kopierte die Generatorlogik.</summary>
    private static void TabellenfuehrerTrifftBestplatziertenNeuenGegner(
        IReadOnlyList<Spiel> spiele, int spieltag, IReadOnlyList<int> tabelle, IReadOnlySet<int> teams)
    {
        tabelle.Should().BeEquivalentTo(teams, "vor Spieltag {0} stehen alle Teams in der Tabelle", spieltag);
        int fuehrender = tabelle[0];
        var fruehereGegner = spiele.Where(s => s.Spieltag < spieltag).SelectMany(s => Gegner(s, fuehrender)).ToHashSet();
        int erwartet = tabelle.Skip(1).First(t => !fruehereGegner.Contains(t));

        spiele.Where(s => s.Spieltag == spieltag).SelectMany(s => Gegner(s, fuehrender)).Should().ContainSingle()
            .Which.Should().Be(erwartet, "der Tabellenführer {0} trifft an Spieltag {1} auf den bestplatzierten neuen Gegner",
                fuehrender, spieltag);
    }

    private static IEnumerable<int> Gegner(Spiel spiel, int team) =>
        spiel.HeimMannschaftId == team ? [spiel.AuswaertsMannschaftId!.Value]
        : spiel.AuswaertsMannschaftId == team ? [spiel.HeimMannschaftId!.Value] : [];
}
