using FluentAssertions;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Zufall;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Statistiken;

/// <summary>Die Auswertungen der Statistik passen zueinander und zum Spielplan (#776, Hebel 4 aus #732) — die
/// Invarianten, die vorher der GUI-Test <c>StatistikAuswertungenTests</c> über Bildschirmzeilen prüfte, an drei
/// simulierten Spieltagen einer Liga mit echtem Heimrecht: Heim + Auswärts ergibt Gesamt, die Form über höchstens fünf
/// Spiele deckt hier alle Spiele ab, „Tore und Zu-Null“ folgt aus den Ergebnissen, der Tabellenstand nach dem letzten
/// gespielten Spieltag ist die aktuelle Tabelle und nach dem 1. Spieltag steht die Reihenfolge nach den Punkten dieses
/// Spieltags. Geprüft werden Invarianten, keine festen Werte.</summary>
public class StatistikAuswertungenKonsistenzTests
{
    private const int TEAMS = 8;
    private const int SPIELTAGE = 3;
    private const int SPIELE_JE_SPIELTAG = TEAMS / 2;
    private const int RUNDE = 1;

    private sealed record Liga(
        IReadOnlyList<MannschaftsSpiel> Sichten, IReadOnlyList<Spiel> Spiele, TabellenService Tabellen);

    private static async Task<Liga> SimulierteLigaAsync(int seed)
    {
        var ctx = SimulationsDienste.NeuerContext(); // lebt mit dem Ergebnis: der TabellenService liest später daraus
        LigaAnlegen(ctx);
        var dienste = new SpielplanDienste(ctx);
        await dienste.Spielplan.GenerierenAsync(RUNDE, [.. Enumerable.Range(1, TEAMS)]);
        var simulation = SimulationsDienste.Service(ctx, TestZufall.Folge());
        for (int spieltag = 1; spieltag <= SPIELTAGE; spieltag++)
            await simulation.SpieltageSimulierenAsync(RUNDE, spieltag, seed);

        var statistik = new StatistikService(new SpielRepository(ctx), new TurnierRundeRepository(ctx), new RegelwerkRepository(ctx));
        var spiele = await ctx.Spiele.Include(s => s.Ergebnis).Include(s => s.Ereignisse).Include(s => s.HeimMannschaft).Include(s => s.AuswaertsMannschaft)
            .Where(s => s.Status == SpielStatus.Abgeschlossen).ToListAsync();
        return new Liga(await statistik.MannschaftsSpieleLadenAsync(1), spiele, dienste.TabellenService);
    }

    private static void LigaAnlegen(TurnierverwaltungDbContext ctx)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Turnier" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.TurnierRunden.Add(new TurnierRunde
        {
            Id = RUNDE, TurnierInstanzId = 1, Name = "Saison", Reihenfolge = 1, Rundenart = Rundenart.Liga,
            EingangsMannschaftsanzahl = TEAMS, AusgangsMannschaftsanzahl = TEAMS, RegelwerkId = 1
        });
        for (int id = 1; id <= TEAMS; id++)
            ctx.Mannschaften.Add(new Mannschaft
            {
                Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1,
                OffensivRating = 60 + 3 * id, MittelfeldRating = 60 + 3 * id, DefensivRating = 60 + 3 * id,
                Heimstaerke = 100, Auswaertsstaerke = 100
            });
        ctx.SaveChanges();
    }

    public static TheoryData<int> Seeds => new() { 4711, 1, 2 };

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task Gesamtbilanz_JedesTeamHatAlleSpieleUndDiePunkteStimmen(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);

        liga.Spiele.Should().HaveCount(SPIELTAGE * SPIELE_JE_SPIELTAG);
        var gesamt = StatistikBerechnung.BilanzRangliste(liga.Sichten);
        gesamt.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(Enumerable.Range(1, TEAMS));
        foreach (var e in gesamt)
        {
            e.Bilanz.Spiele.Should().Be(SPIELTAGE, e.Mannschaft.Name);
            (e.Bilanz.Siege + e.Bilanz.Unentschieden + e.Bilanz.Niederlagen).Should().Be(SPIELTAGE, e.Mannschaft.Name);
            e.Bilanz.Punkte.Should().Be(3 * e.Bilanz.Siege + e.Bilanz.Unentschieden, e.Mannschaft.Name);
        }
        gesamt.Sum(e => e.Bilanz.Tore).Should().Be(gesamt.Sum(e => e.Bilanz.Gegentore), "jedes Tor ist ein Gegentor");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task HeimPlusAuswaerts_ErgibtGesamt_UndFormDeckt3SpieleAb(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);
        var gesamt = StatistikBerechnung.BilanzRangliste(liga.Sichten).ToDictionary(e => e.Mannschaft.Id, e => e.Bilanz);
        var heim = StatistikBerechnung.BilanzRangliste(liga.Sichten, SpielortFilter.Heim).ToDictionary(e => e.Mannschaft.Id, e => e.Bilanz);
        var auswaerts = StatistikBerechnung.BilanzRangliste(liga.Sichten, SpielortFilter.Auswaerts).ToDictionary(e => e.Mannschaft.Id, e => e.Bilanz);
        var form = StatistikBerechnung.Formtabelle(liga.Sichten).ToDictionary(e => e.Mannschaft.Id);

        heim.Keys.Concat(auswaerts.Keys).Should().OnlyContain(id => gesamt.ContainsKey(id));
        var leer = new Bilanz(0, 0, 0, 0, 0, 0, 0);
        foreach (var (id, bilanz) in gesamt)
        {
            var h = heim.GetValueOrDefault(id, leer);
            var a = auswaerts.GetValueOrDefault(id, leer);
            (h.Spiele + a.Spiele, h.Siege + a.Siege, h.Unentschieden + a.Unentschieden, h.Niederlagen + a.Niederlagen)
                .Should().Be((bilanz.Spiele, bilanz.Siege, bilanz.Unentschieden, bilanz.Niederlagen), "Team {0}", id);
            (h.Punkte + a.Punkte, h.Tore + a.Tore, h.Gegentore + a.Gegentore)
                .Should().Be((bilanz.Punkte, bilanz.Tore, bilanz.Gegentore), "Team {0}", id);
            form[id].Punkte.Should().Be(bilanz.Punkte, "bei {0} Spielen zählt die Form alle – Team {1}", SPIELTAGE, id);
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task ToreUndZuNull_FolgenAusDenErgebnissenDesSpielplans(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);
        var gesamt = StatistikBerechnung.BilanzRangliste(liga.Sichten).ToDictionary(e => e.Mannschaft.Id, e => e.Bilanz);
        var tore = StatistikBerechnung.ToreUndZuNull(liga.Sichten);

        tore.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(gesamt.Keys);
        foreach (var e in tore)
        {
            var eigene = liga.Spiele.Where(s => s.HeimMannschaftId == e.Mannschaft.Id || s.AuswaertsMannschaftId == e.Mannschaft.Id)
                .Select(s => s.HeimMannschaftId == e.Mannschaft.Id
                    ? (Tore: s.Ergebnis!.HeimToreGesamt, Gegen: s.Ergebnis.AuswaertsToreGesamt)
                    : (Tore: s.Ergebnis!.AuswaertsToreGesamt, Gegen: s.Ergebnis.HeimToreGesamt)).ToList();
            (e.Tore, e.Gegentore).Should().Be((gesamt[e.Mannschaft.Id].Tore, gesamt[e.Mannschaft.Id].Gegentore), e.Mannschaft.Name);
            e.ZuNullSpiele.Should().Be(eigene.Count(t => t.Gegen == 0), "Zu-Null-Spiele von {0}", e.Mannschaft.Name);
            e.SpieleOhneEigenesTor.Should().Be(eigene.Count(t => t.Tore == 0), "Spiele ohne Tor von {0}", e.Mannschaft.Name);
        }
        tore.Sum(e => e.Tore).Should().Be(liga.Spiele.Sum(s => s.Ergebnis!.HeimToreGesamt + s.Ergebnis.AuswaertsToreGesamt),
            "alle Tore des Spielplans");
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task HalbzeitSerienFairplayVerbaende_ZaehlenAlleTeamsUndAlleSpiele(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);
        var teams = Enumerable.Range(1, TEAMS).ToList();

        var halbzeit = StatistikBerechnung.Halbzeittabelle(liga.Sichten);
        halbzeit.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(teams);
        halbzeit.Should().OnlyContain(e => e.Bilanz.Spiele == SPIELTAGE
            && e.Bilanz.Siege + e.Bilanz.Unentschieden + e.Bilanz.Niederlagen == SPIELTAGE);
        StatistikBerechnung.Serien(liga.Sichten).Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(teams);
        var fairplay = StatistikBerechnung.Fairplay(liga.Sichten);
        fairplay.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(teams);
        fairplay.Should().OnlyContain(e => e.Spiele == SPIELTAGE);
        var verbaende = StatistikBerechnung.Verbaende(liga.Sichten);
        verbaende.Should().NotBeEmpty().And.OnlyContain(v => v.Mannschaften <= TEAMS
            && v.Bilanz.Siege + v.Bilanz.Unentschieden + v.Bilanz.Niederlagen == v.Bilanz.Spiele);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task Tabellenverlauf_AktuellerStandIstDieTabelleDesSpielplans_UndNachSpieltag1NachPunkten(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);

        var aktuell = await liga.Tabellen.TabelleBerechnenAsync(RUNDE);
        var nachLetztem = await liga.Tabellen.TabelleBerechnenAsync(RUNDE, bisSpieltag: SPIELTAGE);
        nachLetztem.Select(e => (e.Mannschaft.Id, e.Punkte, e.Tore, e.Gegentore))
            .Should().Equal(aktuell.Select(e => (e.Mannschaft.Id, e.Punkte, e.Tore, e.Gegentore)),
                "der Stand nach dem letzten gespielten Spieltag ist der aktuelle");

        var nachErstem = await liga.Tabellen.TabelleBerechnenAsync(RUNDE, bisSpieltag: 1);
        var punkteErsterSpieltag = liga.Spiele.Where(s => s.Spieltag == 1).SelectMany(s => new[]
        {
            (Team: s.HeimMannschaftId!.Value, Punkte: PunkteFuer(s, s.HeimMannschaftId.Value)),
            (Team: s.AuswaertsMannschaftId!.Value, Punkte: PunkteFuer(s, s.AuswaertsMannschaftId.Value)),
        }).ToDictionary(p => p.Team, p => p.Punkte);
        nachErstem.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(punkteErsterSpieltag.Keys);
        nachErstem.Select(e => punkteErsterSpieltag[e.Mannschaft.Id]).Should().BeInDescendingOrder("nach dem 1. Spieltag");
    }

    /// <summary>Großchancen (#431): Statistik und Spielbericht passen zusammen — je Mannschaft höchstens so viele Tore
    /// aus Großchancen wie Großchancen und wie Tore überhaupt, höchstens so viele vergebene Elfmeter wie Großchancen;
    /// die Tore der Ereignisse (Zeitleiste des Berichts) ergeben den Spielstand, vergebene Großchancen verändern ihn nicht.
    /// Die Seed-Folge ist fest, die zwölf Spiele enthalten bei rund 1,3 Großchancen je Team und Spiel sicher welche.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task Grosschancen_PassenZuDenToren_UndDieEreignisseZumSpielstand(int seed)
    {
        var liga = await SimulierteLigaAsync(seed);

        var auswertung = StatistikBerechnung.Grosschancen(liga.Sichten);
        var tore = StatistikBerechnung.ToreUndZuNull(liga.Sichten).ToDictionary(e => e.Mannschaft.Id);
        auswertung.SpieleMitChancendaten.Should().Be(liga.Spiele.Count, "ausführlich simulierte Spiele haben Chancendaten");
        auswertung.Eintraege.Should().NotBeEmpty().And.OnlyContain(e => tore.ContainsKey(e.Mannschaft.Id));
        auswertung.Eintraege.Sum(e => e.Grosschancen).Should().BeGreaterThan(0);
        foreach (var e in auswertung.Eintraege)
        {
            e.Spiele.Should().BeGreaterThan(0, e.Mannschaft.Name);
            e.Tore.Should().BeLessThanOrEqualTo(e.Grosschancen, "Tore aus Großchancen ≤ Großchancen – {0}", e.Mannschaft.Name);
            e.ElfmeterVergeben.Should().BeLessThanOrEqualTo(e.Grosschancen, "vergebene Elfmeter ≤ Großchancen – {0}", e.Mannschaft.Name);
            e.Tore.Should().BeLessThanOrEqualTo(tore[e.Mannschaft.Id].Tore, "Tore aus Großchancen ≤ alle Tore – {0}", e.Mannschaft.Name);
        }

        foreach (var spiel in liga.Spiele)
        {
            int Tore(int team) => spiel.Ereignisse.Count(e => e.MannschaftId == team
                && e.EreignisArt is EreignisArt.Tor or EreignisArt.GoldenGoal or EreignisArt.SilverGoal);
            (Tore(spiel.HeimMannschaftId!.Value), Tore(spiel.AuswaertsMannschaftId!.Value))
                .Should().Be((spiel.Ergebnis!.HeimToreGesamt, spiel.Ergebnis.AuswaertsToreGesamt),
                    "die Tore der Ereignisse ergeben den Stand – {0}", spiel.Id);
        }
    }

    private static int PunkteFuer(Spiel spiel, int team)
    {
        var e = spiel.Ergebnis!;
        if (e.HeimToreGesamt == e.AuswaertsToreGesamt) return 1;
        bool heimGewinnt = e.HeimToreGesamt > e.AuswaertsToreGesamt;
        return heimGewinnt == (spiel.HeimMannschaftId == team) ? 3 : 0;
    }
}
