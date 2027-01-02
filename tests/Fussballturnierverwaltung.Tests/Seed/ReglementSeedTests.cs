using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>Issue #484 (K11): die Reglemente der Vorlagen samt Entscheidungsspielen, in einer leeren und in einer
/// bestehenden Datenbank.</summary>
public class ReglementSeedTests
{
    private const string WM = "FIFA WM";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Vorlage, Variante, Runde → Regelwerk laut der Tabelle im Issue.</summary>
    public static TheoryData<string, string, string, string> Vorlagen => new()
    {
        { "Bundesliga", "18 Teams", "Saison", ReglementSeedDaten.BUNDESLIGA },
        { "2. Bundesliga", "18 Teams", "Saison", ReglementSeedDaten.BUNDESLIGA },
        { "Premier League", "20 Teams", "Saison", ReglementSeedDaten.PREMIER_LEAGUE },
        { "Serie A", "20 Teams", "Saison", ReglementSeedDaten.SERIE_A },
        { "La Liga", "20 Teams", "Saison", ReglementSeedDaten.LA_LIGA },
        { "Ligue 1", "18 Teams", "Saison", ReglementSeedDaten.LIGUE_1 },
        { "Österreichische Bundesliga", "12 Teams · Meister- und Qualifikationsgruppe", "Grunddurchgang", ReglementSeedDaten.OESTERREICH },
        { "Österreichische Bundesliga", "12 Teams · Meister- und Qualifikationsgruppe", "Meistergruppe", ReglementSeedDaten.OESTERREICH },
        { "Belgische Pro League", "16 Teams · Play-offs 2024/25", "Grunddurchgang", ReglementSeedDaten.BELGIEN_GRUNDDURCHGANG },
        { "Belgische Pro League", "16 Teams · Play-offs 2024/25", "Europe-Play-offs", TurnierVorlagenSeedDaten.LIGA_PLAYOFFS_PUNKTEUEBERNAHME },
        { WM, TurnierVorlagenSeedDaten.WM_16_TEAMS_1958, "Gruppenphase", ReglementSeedDaten.WM_1958_GRUPPENPHASE },
        { WM, TurnierVorlagenSeedDaten.WM_16_TEAMS_1958, "Viertelfinale", TurnierVorlagenSeedDaten.WM_VERLAENGERUNG_LOS },
        { WM, TurnierVorlagenSeedDaten.WM_16_TEAMS_1962_BIS_1970, "Gruppenphase", TurnierVorlagenSeedDaten.WM_VERLAENGERUNG_LOS },
    };

    [Theory]
    [MemberData(nameof(Vorlagen))]
    public async Task LeereDatenbank_VorlageNutztIhrReglement(string vorlage, string variante, string runde, string regelwerk)
    {
        await using var ctx = await GeseedetAsync();

        (await RegelwerkDerRundeAsync(ctx, vorlage, variante, runde)).Should().Be(regelwerk);
    }

    [Fact]
    public async Task SerieA_EntscheidungsspielVorAllenAnderenKriterien_UmTitelUndAbstieg()
    {
        await using var ctx = await GeseedetAsync();

        var set = await ctx.RankingRegelSets.Include(s => s.Eintraege).ThenInclude(e => e.RankingRegel)
            .Include(s => s.Entscheidungsspielregeln)
            .SingleAsync(s => s.Name == ReglementSeedDaten.SERIE_A, Ct);

        set.Eintraege.OrderBy(e => e.Reihenfolge).Select(e => e.RankingRegel.Regelart).Should().Equal(
            RankingRegelArt.Punkte, RankingRegelArt.Entscheidungsspiel, RankingRegelArt.DirekterVergleichPunkte,
            RankingRegelArt.DirekterVergleichTordifferenz, RankingRegelArt.Tordifferenz, RankingRegelArt.ErzielteTore,
            RankingRegelArt.Losentscheid);
        set.Entscheidungsspielregeln.Select(r => (r.Anlass, r.Format, r.Spielort, r.RemisErlaubt)).Should().BeEquivalentTo(
        [
            (EntscheidungsspielAnlass.Titel, EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.BesserPlatzierter, false),
            (EntscheidungsspielAnlass.Abstieg, EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter, false),
        ]);
    }

    /// <summary>Welche Platzgrenzen eine Vorlage damit wirklich hat: oberer Platz je Grenze.</summary>
    [Theory]
    [InlineData("Bundesliga", "18 Teams", "Saison", new[] { 1, 4, 5, 6, 15, 16 })]
    [InlineData("Serie A", "20 Teams", "Saison", new[] { 1, 17 })]
    [InlineData("Ligue 1", "18 Teams", "Saison", new int[0])]
    [InlineData(WM, TurnierVorlagenSeedDaten.WM_16_TEAMS_1958, "Gruppenphase", new[] { 2 })]
    public async Task Vorlage_HatDiePlatzgrenzenIhresReglements(string vorlage, string variante, string rundenName, int[] plaetze)
    {
        await using var ctx = await GeseedetAsync();
        var runde = await RundeAsync(ctx, vorlage, variante, rundenName);
        var ausgehend = await ctx.Uebergangsregeln.Include(u => u.ZielRunde).Where(u => u.QuellRundeId == runde.Id).ToListAsync(Ct);
        var regeln = await ctx.Regelwerke.Where(r => r.Id == runde.RegelwerkId)
            .SelectMany(r => r.RankingRegelSet!.Entscheidungsspielregeln)
            .ToListAsync(Ct);
        var rahmen = new Entscheidungsspielrahmen(
            TabellenZonen.Ermitteln(ausgehend, runde.TabellenBereiche),
            runde.Rundenart == Rundenart.Liga && ausgehend.Count == 0, regeln);

        int teams = runde.Rundenart == Rundenart.Gruppenphase ? 4 : runde.EingangsMannschaftsanzahl;
        rahmen.Grenzen(runde.Rundenart == Rundenart.Gruppenphase ? 1 : null, teams).Select(g => g.Platz).Should().Equal(plaetze);
    }

    [Fact]
    public async Task BestehendeDatenbank_ErhaeltDieselbenVorlagenWieEineLeere()
    {
        var optionen = NeueDatenbank();
        await using (var ctx = new TurnierverwaltungDbContext(optionen))
        {
            await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync(Ct);
            await StandVorEntscheidungsspielenHerstellenAsync(ctx);
        }

        await using var nachgeruestet = new TurnierverwaltungDbContext(optionen);
        await SeedTestDienst.Erzeugen(nachgeruestet).InitialisierenAsync(Ct);
        await using var frisch = await GeseedetAsync();

        (await RegelwerkeJeRundeAsync(nachgeruestet)).Should().BeEquivalentTo(await RegelwerkeJeRundeAsync(frisch));
        var alt = await nachgeruestet.TurnierInstanzen.SingleAsync(
            i => i.Name == WM && i.Variante == TurnierVorlagenSeedDaten.WM_16_TEAMS_1962_BIS_1970, Ct);
        alt.Startdatum.Should().Be(new DateOnly(1962, 1, 1));
        (await SeedTestDienst.Erzeugen(nachgeruestet).InitialisierenAsync(Ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task BestehendeDatenbank_VomNutzerUmgestellteVorlageBleibt()
    {
        var optionen = NeueDatenbank();
        await using (var ctx = new TurnierverwaltungDbContext(optionen))
        {
            await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync(Ct);
            var runde = await RundeAsync(ctx, "Serie A", "20 Teams", "Saison");
            runde.RegelwerkId = (await ctx.Regelwerke.SingleAsync(
                r => r.Name == TurnierVorlagenSeedDaten.FIFA_STANDARD_MODERN, Ct)).Id;
            await ctx.SaveChangesAsync(Ct);
        }

        await using var nachgeruestet = new TurnierverwaltungDbContext(optionen);
        await SeedTestDienst.Erzeugen(nachgeruestet).InitialisierenAsync(Ct);

        (await RegelwerkDerRundeAsync(nachgeruestet, "Serie A", "20 Teams", "Saison"))
            .Should().Be(TurnierVorlagenSeedDaten.FIFA_STANDARD_MODERN);
    }

    // ── Hilfen ─────────────────────────────────────────────────────────────────

    private static DbContextOptions<TurnierverwaltungDbContext> NeueDatenbank() =>
        new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private static async Task<TurnierverwaltungDbContext> GeseedetAsync()
    {
        var ctx = new TurnierverwaltungDbContext(NeueDatenbank());
        await SeedTestDienst.Erzeugen(ctx).InitialisierenAsync(Ct);
        return ctx;
    }

    // Stand vor #484: Ligen auf den zwei allgemeinen Regelwerken, keine Reglemente, die WM 1958 noch Teil der
    // Vorlage „1958–1970“.
    private static async Task StandVorEntscheidungsspielenHerstellenAsync(TurnierverwaltungDbContext ctx)
    {
        var wm1958 = await ctx.TurnierInstanzen.Include(i => i.Runden).ThenInclude(r => r.Uebergangsregeln)
            .Include(i => i.Auslosungen)
            .SingleAsync(i => i.Name == WM && i.Variante == TurnierVorlagenSeedDaten.WM_16_TEAMS_1958, Ct);
        ctx.Uebergangsregeln.RemoveRange(wm1958.Runden.SelectMany(r => r.Uebergangsregeln));
        ctx.Auslosungen.RemoveRange(wm1958.Auslosungen);
        ctx.TurnierInstanzen.Remove(wm1958);

        var wm1962 = await ctx.TurnierInstanzen.SingleAsync(
            i => i.Name == WM && i.Variante == TurnierVorlagenSeedDaten.WM_16_TEAMS_1962_BIS_1970, Ct);
        wm1962.Variante = "16 Teams · 1958–1970";
        wm1962.Startdatum = new DateOnly(1958, 1, 1);

        var regelwerke = await ctx.Regelwerke.ToListAsync(Ct);
        var neue = ReglementSeedDaten.Sets().Select(s => s.Name).ToHashSet();
        string[] direkterVergleich = [ReglementSeedDaten.LA_LIGA, ReglementSeedDaten.SERIE_A, ReglementSeedDaten.OESTERREICH];
        foreach (var runde in await ctx.TurnierRunden.Where(r => r.TurnierInstanz.Status == TurnierStatus.Vorlage).ToListAsync(Ct))
        {
            var name = regelwerke.FirstOrDefault(r => r.Id == runde.RegelwerkId)?.Name;
            if (name is null || !neue.Contains(name)) continue;
            runde.RegelwerkId = regelwerke.Single(r => r.Name == (direkterVergleich.Contains(name)
                ? TurnierVorlagenSeedDaten.LIGA_DIREKTER_VERGLEICH
                : TurnierVorlagenSeedDaten.LIGA_TORDIFFERENZ)).Id;
        }
        ctx.Regelwerke.RemoveRange(regelwerke.Where(r => neue.Contains(r.Name)));
        ctx.RankingRegelSets.RemoveRange(await ctx.RankingRegelSets.Include(s => s.Eintraege)
            .Include(s => s.Entscheidungsspielregeln).Where(s => neue.Contains(s.Name)).ToListAsync(Ct));
        await ctx.SaveChangesAsync(Ct);
    }

    private static Task<TurnierRunde> RundeAsync(TurnierverwaltungDbContext ctx, string vorlage, string variante, string runde) =>
        ctx.TurnierRunden.Include(r => r.TabellenBereiche).SingleAsync(r =>
            r.Name == runde && r.TurnierInstanz.Name == vorlage && r.TurnierInstanz.Variante == variante
            && r.TurnierInstanz.Status == TurnierStatus.Vorlage, Ct);

    private static async Task<string> RegelwerkDerRundeAsync(
        TurnierverwaltungDbContext ctx, string vorlage, string variante, string rundenName)
    {
        var runde = await RundeAsync(ctx, vorlage, variante, rundenName);
        return (await ctx.Regelwerke.SingleAsync(r => r.Id == runde.RegelwerkId, Ct)).Name;
    }

    private static async Task<List<string>> RegelwerkeJeRundeAsync(TurnierverwaltungDbContext ctx)
    {
        var namen = await ctx.Regelwerke.ToDictionaryAsync(r => r.Id, r => r.Name, Ct);
        var runden = await ctx.TurnierRunden.Include(r => r.TurnierInstanz)
            .Where(r => r.TurnierInstanz.Status == TurnierStatus.Vorlage)
            .ToListAsync(Ct);
        return
        [
            .. runden.Select(r => $"{r.TurnierInstanz.Name} · {r.TurnierInstanz.Variante} · {r.Name}: "
                + (r.RegelwerkId is { } id ? namen[id] : "–"))
        ];
    }
}
