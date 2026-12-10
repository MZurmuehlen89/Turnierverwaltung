using FluentAssertions;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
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

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>Kernablauf eines Turniers aus zwei Vierergruppen, Halbfinale über Kreuz, Spiel um Platz 3 und Finale
/// (#775, Hebel 4 aus #732) — die Fachprüfungen, die vorher die GUI-Tests <c>TurnierAblaufTests</c> und
/// <c>TurnierVonHandAblaufTests</c> über Bildschirmzeilen machten. Aufbau wie in der App
/// (<see cref="SpielplanDienste"/>, <see cref="SimulationsDienste"/>), Runde für Runde simuliert.
/// Geprüft werden Invarianten, keine festen Werte.</summary>
public class GruppenUndKoAblaufTests
{
    private const int TEAMS = 8;
    private const int SPIELE_GRUPPENPHASE = 12;
    private const int GRUPPENPHASE = 1, HALBFINALE = 2, SPIEL_UM_PLATZ_DREI = 3, FINALE = 4;

    private sealed record Ablauf(
        TurnierverwaltungDbContext Ctx, SpielplanDienste Dienste, IReadOnlyList<Spiel> Gruppenspiele,
        IReadOnlyList<Spiel> Halbfinale, IReadOnlyList<Spiel> PlatzDrei, IReadOnlyList<Spiel> Finale);

    private static void TurnierAnlegen(TurnierverwaltungDbContext ctx)
    {
        ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        ctx.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Turnier" });
        ctx.Laender.Add(new Land { Id = 1, Name = "Land", Kurzname = "L", FifaCode = "LAN", VerbandId = 1 });
        ctx.Regelwerke.Add(new Regelwerk { Id = 1, Name = "Standard" });
        ctx.Entscheidungsverfahren.Add(new EntscheidungsVerfahren
            { Id = 1, RegelwerkId = 1, Reihenfolge = 1, VerfahrenArt = VerfahrenArt.Elfmeterschiessen });
        for (int id = 1; id <= TEAMS; id++)
            ctx.Mannschaften.Add(new Mannschaft
            {
                Id = id, Name = $"Team {id}", Kurzname = $"T{id}", LandId = 1,
                OffensivRating = 60 + id, MittelfeldRating = 60 + id, DefensivRating = 60 + id,
                Heimstaerke = 100, Auswaertsstaerke = 100
            });
        ctx.TurnierRunden.AddRange(
            Runde(GRUPPENPHASE, "Gruppenphase", Rundenart.Gruppenphase, TEAMS, 4, gruppen: 2),
            Runde(HALBFINALE, "Halbfinale", Rundenart.KoRunde, 4, 2),
            Runde(SPIEL_UM_PLATZ_DREI, "Spiel um Platz 3", Rundenart.SpielUmPlatzDrei, 2, 1),
            Runde(FINALE, "Finale", Rundenart.Finale, 2, 1));
        // Das Halbfinale über Kreuz, wie es die Vorbelegung der App anlegt.
        ctx.Spiele.AddRange(
            HalbfinalSpiel(100, "1. Gruppe A", "2. Gruppe B"),
            HalbfinalSpiel(101, "1. Gruppe B", "2. Gruppe A"));
        ctx.SaveChanges();
    }

    #pragma warning disable S107 // Testdaten-Anleger mit gleichförmigen Pflichtwerten, ein Datenobjekt verschöbe nur die Werte (#517)
    private static TurnierRunde Runde(int id, string name, Rundenart art, int eingang, int ausgang, int? gruppen = null) => new()
    {
        Id = id, TurnierInstanzId = 1, Name = name, Reihenfolge = id, Rundenart = art,
        EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = ausgang, RegelwerkId = 1, GruppenAnzahl = gruppen
    };
    #pragma warning restore S107

    private static Spiel HalbfinalSpiel(int id, string heim, string auswaerts) => new()
    {
        Id = id, TurnierInstanzId = 1, TurnierRundeId = HALBFINALE, Spielnummer = id,
        HeimPlatzhalterName = heim, AuswaertsPlatzhalterName = auswaerts, Status = SpielStatus.Geplant
    };

    /// <summary>Gruppenphase erzeugen und simulieren, dann die Halbfinal-Platzhalter auflösen, simulieren und
    /// Finale sowie Spiel um Platz 3 nachziehen — in der Reihenfolge, in der der Nutzer es tut.</summary>
    private static async Task<Ablauf> DurchspielenAsync(int seed)
    {
        var ctx = SimulationsDienste.NeuerContext();
        TurnierAnlegen(ctx);
        var dienste = new SpielplanDienste(ctx);
        var simulation = SimulationsDienste.Service(ctx, TestZufall.Folge());

        // Auslosungsergebnis wie die App es speichert: je Gruppe (PaarungsNummer) ihre Teams
        await dienste.Spielplan.GenerierenAusAuslosungAsync(GRUPPENPHASE,
        [.. Enumerable.Range(1, TEAMS).Select(id => new AuslosungsErgebnis
            { Id = id, PaarungsNummer = id % 2 + 1, HeimMannschaftId = id })]);
        await simulation.RundeSimulierenAsync(GRUPPENPHASE, seed);
        await dienste.Aufloesung.RundeAufloesenAsync(HALBFINALE);
        await simulation.RundeSimulierenAsync(HALBFINALE, seed);
        await dienste.Finale.AbgleichenAsync(1);
        await simulation.RundeSimulierenAsync(SPIEL_UM_PLATZ_DREI, seed);
        await simulation.RundeSimulierenAsync(FINALE, seed);

        return new Ablauf(ctx, dienste, SpieleDer(ctx, GRUPPENPHASE), SpieleDer(ctx, HALBFINALE),
            SpieleDer(ctx, SPIEL_UM_PLATZ_DREI), SpieleDer(ctx, FINALE));
    }

    private static List<Spiel> SpieleDer(TurnierverwaltungDbContext ctx, int rundeId) =>
        [.. ctx.Spiele.Include(s => s.Ergebnis).Include(s => s.HeimMannschaft).Include(s => s.AuswaertsMannschaft)
            .Where(s => s.TurnierRundeId == rundeId).OrderBy(s => s.Spielnummer)];

    private static IEnumerable<int> Teams(IEnumerable<Spiel> spiele) =>
        spiele.SelectMany(s => new[] { s.HeimMannschaftId!.Value, s.AuswaertsMannschaftId!.Value });

    private static int Sieger(Spiel s) => s.Ergebnis!.SiegerMannschaftId!.Value;

    private static int Verlierer(Spiel s) => Sieger(s) == s.HeimMannschaftId ? s.AuswaertsMannschaftId!.Value : s.HeimMannschaftId!.Value;

    /// <summary>Die Gruppen aus den Gruppenspielen: Wer gegeneinander spielt, ist in derselben Gruppe.</summary>
    private static List<HashSet<int>> Gruppen(IEnumerable<Spiel> gruppenspiele)
    {
        var gruppen = new List<HashSet<int>>();
        foreach (var spiel in gruppenspiele)
        {
            var treffer = gruppen.Where(g => g.Contains(spiel.HeimMannschaftId!.Value) || g.Contains(spiel.AuswaertsMannschaftId!.Value)).ToList();
            var gruppe = new HashSet<int>(treffer.SelectMany(g => g)) { spiel.HeimMannschaftId!.Value, spiel.AuswaertsMannschaftId!.Value };
            gruppen.RemoveAll(treffer.Contains);
            gruppen.Add(gruppe);
        }
        return gruppen;
    }

    // ── Invarianten ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData(4711)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task MiniTurnier_KomplettDurchgespielt_ErgibtStimmigesErgebnis(int seed)
    {
        var ablauf = await DurchspielenAsync(seed);
        await using var ctx = ablauf.Ctx;

        // Alle 16 Spiele gespielt, in jeder Runde die erwartete Anzahl
        var alle = new[] { ablauf.Gruppenspiele, ablauf.Halbfinale, ablauf.PlatzDrei, ablauf.Finale }.SelectMany(s => s).ToList();
        (ablauf.Gruppenspiele.Count, ablauf.Halbfinale.Count, ablauf.PlatzDrei.Count, ablauf.Finale.Count)
            .Should().Be((SPIELE_GRUPPENPHASE, 2, 1, 1));
        alle.Should().OnlyContain(s => s.Status == SpielStatus.Abgeschlossen && s.Ergebnis != null);
        Teams(ablauf.Gruppenspiele).Distinct().Should().HaveCount(TEAMS);

        // K.-o.-Runden folgerichtig: kein Unentschieden, Halbfinalsieger spielen das Finale, Verlierer um Platz 3
        var koSpiele = new[] { ablauf.Halbfinale, ablauf.PlatzDrei, ablauf.Finale }.SelectMany(s => s).ToList();
        koSpiele.Should().OnlyContain(s => s.Ergebnis!.SiegerMannschaftId != null, "ein K.-o.-Spiel hat immer einen Sieger");
        Teams(ablauf.Halbfinale).Should().HaveCount(4).And.BeSubsetOf(Teams(ablauf.Gruppenspiele));
        Teams(ablauf.Finale).Should().BeEquivalentTo(ablauf.Halbfinale.Select(Sieger));
        Teams(ablauf.PlatzDrei).Should().BeEquivalentTo(ablauf.Halbfinale.Select(Verlierer));

        // Gesamtbilanz (Statistik „Gesamt“): Halbfinalisten 5 Spiele, alle anderen 3
        var statistik = new StatistikService(new SpielRepository(ctx), new TurnierRundeRepository(ctx), new RegelwerkRepository(ctx));
        var bilanz = StatistikBerechnung.BilanzRangliste(await statistik.MannschaftsSpieleLadenAsync(1));
        var halbfinalisten = Teams(ablauf.Halbfinale).ToHashSet();
        bilanz.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(Enumerable.Range(1, TEAMS));
        foreach (var eintrag in bilanz)
        {
            var b = eintrag.Bilanz;
            b.Spiele.Should().Be(halbfinalisten.Contains(eintrag.Mannschaft.Id) ? 5 : 3, eintrag.Mannschaft.Name);
            (b.Siege + b.Unentschieden + b.Niederlagen).Should().Be(b.Spiele, eintrag.Mannschaft.Name);
            b.Punkte.Should().Be(3 * b.Siege + b.Unentschieden, eintrag.Mannschaft.Name);
        }
        bilanz.Sum(e => e.Bilanz.Tore).Should().Be(bilanz.Sum(e => e.Bilanz.Gegentore), "jedes Tor ist ein Gegentor");

        // Platzierungen: Finalsieger, Finalverlierer, Sieger und Verlierer des Spiels um Platz 3
        var runden = await new TurnierRundeRepository(ctx).AlleNachInstanzAsync(1);
        var spiele = await new SpielRepository(ctx).AlleNachInstanzMitEreignissenAsync(1);
        var ausgang = TurnierausgangBerechnung.AusKoRunden(runden, spiele);
        var finale = ablauf.Finale.Single();
        var platzDrei = ablauf.PlatzDrei.Single();
        ausgang.Plaetze.OrderBy(p => p.Platz).Select(p => p.Mannschaft.Id)
            .Should().Equal(Sieger(finale), Verlierer(finale), Sieger(platzDrei), Verlierer(platzDrei));
    }

    [Theory]
    [InlineData(4711)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Halbfinale_PaartUeberKreuz_UndJeGruppeKommenZweiWeiter(int seed)
    {
        var ablauf = await DurchspielenAsync(seed);
        await using var ctx = ablauf.Ctx;

        var gruppen = Gruppen(ablauf.Gruppenspiele);
        gruppen.Should().HaveCount(2).And.OnlyContain(g => g.Count == 4);

        HashSet<int> GruppeVon(int team) => gruppen.Single(g => g.Contains(team));
        foreach (var spiel in ablauf.Halbfinale)
            GruppeVon(spiel.HeimMannschaftId!.Value).Should().NotBeSameAs(GruppeVon(spiel.AuswaertsMannschaftId!.Value),
                "das Halbfinale paart über Kreuz: {0} – {1}", spiel.HeimMannschaft!.Name, spiel.AuswaertsMannschaft!.Name);
        foreach (var gruppe in gruppen)
            Teams(ablauf.Halbfinale).Count(gruppe.Contains).Should().Be(2, "je Gruppe kommen zwei Teams weiter");

        // Es sind die zwei Bestplatzierten jeder Gruppe, und über Kreuz heißt: Erster gegen Zweiten der anderen Gruppe
        var tabellen = await ablauf.Dienste.TabellenService.GruppenTabellenBerechnenAsync(GRUPPENPHASE);
        var ersteUndZweite = tabellen.ToDictionary(t => t.GruppenNummer, t => t.Tabelle.Take(2).Select(e => e.Mannschaft.Id).ToList());
        Teams(ablauf.Halbfinale).Should().BeEquivalentTo(ersteUndZweite.Values.SelectMany(t => t));
        foreach (var spiel in ablauf.Halbfinale)
        {
            var (heim, gast) = (spiel.HeimMannschaftId!.Value, spiel.AuswaertsMannschaftId!.Value);
            var rangHeim = ersteUndZweite.Values.Single(t => t.Contains(heim)).IndexOf(heim);
            var rangGast = ersteUndZweite.Values.Single(t => t.Contains(gast)).IndexOf(gast);
            rangHeim.Should().Be(0, "die Heimseite ist ein Gruppenerster");
            rangGast.Should().Be(1, "die Auswärtsseite ist ein Gruppenzweiter");
        }
    }
}
