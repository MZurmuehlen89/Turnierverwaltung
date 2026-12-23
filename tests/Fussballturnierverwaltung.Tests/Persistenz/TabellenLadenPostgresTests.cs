using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#831: Die Tabellenberechnung liest ihre Spiele am langlebigen Kontext vorbei. Sie darf dort nichts
/// verändern und muss trotzdem den Stand der Datenbank sehen. <c>a</c> ist das andere Gerät, <c>b</c> das eigene.</summary>
public sealed class TabellenLadenPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int RUNDE = 1;
    private const int SPIEL = 1;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verfolgte_Spiele_behalten_alle_Ereignisse()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var spiel = (await new SpielRepository(b).AlleNachInstanzMitEreignissenAsync(RuecknahmeTestdaten.INSTANZ, Ct))
            .Single(s => s.Id == SPIEL);
        var vorher = spiel.Ereignisse.ToList();

        await TabelleAsync(b);

        spiel.Ereignisse.Should().HaveCount(2).And.Equal(vorher);
    }

    [Fact]
    public async Task Ohne_Ereignisse_geladene_Spiele_bekommen_keine_dazu()
    {
        await NeuAnlegenAsync();
        await ErgaenzenDurchAnderesGeraetAsync(EreignisArt.GelbeKarte);
        await using var b = datenbank.NeuerContext();
        await new SpielRepository(b).AlleNachRundeAsync(RUNDE, Ct);
        var vorher = VerfolgteSpielObjekte(b);

        await TabelleAsync(b);

        VerfolgteSpielObjekte(b).Should().Be(vorher);
    }

    [Fact]
    public async Task Fremd_geaendertes_und_zurueckgesetztes_Ergebnis_zaehlt()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        (await TabelleAsync(b)).Single(e => e.Mannschaft.Id == 1).Tore.Should().Be(1);

        await using (var a = datenbank.NeuerContext())
            await new SpielRepository(a).ErgebnisSetzenAsync(SPIEL, new SpielErgebnis { HeimToreRegulaer = 4 }, [], [], Ct);
        (await TabelleAsync(b)).Single(e => e.Mannschaft.Id == 1).Tore.Should().Be(4);

        await using (var a = datenbank.NeuerContext())
            await new SpielRepository(a).ErgebnisseLoeschenAsync([SPIEL], Ct);
        (await TabelleAsync(b)).Should().OnlyContain(e => e.Spiele == 0);
    }

    [Fact]
    public async Task Fremd_ergaenzte_Karte_zaehlt()
    {
        await NeuAnlegenAsync();
        await using (var a = datenbank.NeuerContext())
            await new SpielRepository(a).ErgebnisSetzenAsync(
                SPIEL, new SpielErgebnis { HeimToreRegulaer = 1, AuswaertsToreRegulaer = 1 }, [], [], Ct);
        await using var b = datenbank.NeuerContext();
        (await TabelleAsync(b)).Select(e => e.Mannschaft.Id).Should().Equal(1, 2);

        await ErgaenzenDurchAnderesGeraetAsync(EreignisArt.GelbeKarte);

        (await TabelleAsync(b)).Select(e => e.Mannschaft.Id).Should().Equal(2, 1);
    }

    /// <summary>Eine Karte für Mannschaft 1.</summary>
    private async Task ErgaenzenDurchAnderesGeraetAsync(EreignisArt art)
    {
        await using var a = datenbank.NeuerContext();
        a.SpielEreignisse.Add(new SpielEreignis { SpielId = SPIEL, MannschaftId = 1, EreignisArt = art, Minute = 30 });
        await a.SaveChangesAsync(Ct);
    }

    private static int VerfolgteSpielObjekte(TurnierverwaltungDbContext context) =>
        context.ChangeTracker.Entries().Count(e => e.Entity is Spiel or SpielErgebnis or SpielEreignis);

    private static async Task<IReadOnlyList<TabellenEintrag>> TabelleAsync(TurnierverwaltungDbContext context) =>
        await new TabellenService(
            new TurnierRundeRepository(context), new SpielRepository(context), new RegelwerkRepository(context),
            new RanglisteRepository(context), new AuslosungRepository(context), new UebergangsregelRepository(context))
            .TabelleBerechnenAsync(RUNDE, ct: Ct);

    /// <summary>Das Turnier der Rücknahme-Tests, Runde 1 als Liga, sortiert nach Punkten und Fairplay.</summary>
    private async Task NeuAnlegenAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using var context = datenbank.NeuerContext();
        var tabellen = context.Model.GetEntityTypes().Select(t => $"\"{t.GetTableName()}\"").Distinct();
        var sql = $"TRUNCATE {string.Join(", ", tabellen)} RESTART IDENTITY CASCADE";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
        await RuecknahmeTestdaten.AnlegenAsync(context);
        (await context.TurnierRunden.SingleAsync(r => r.Id == RUNDE, Ct)).Rundenart = Rundenart.Liga;
        (await context.Regelwerke.SingleAsync(Ct)).RankingRegelSet = new RankingRegelSet
        {
            Name = "Fairplay",
            Eintraege =
            [
                new() { Reihenfolge = 1, RankingRegel = new() { Regelart = RankingRegelArt.Punkte, Sortierrichtung = Sortierrichtung.Absteigend } },
                new() { Reihenfolge = 2, RankingRegel = new() { Regelart = RankingRegelArt.FairplayWertung, Sortierrichtung = Sortierrichtung.Absteigend } },
            ],
        };
        await context.SaveChangesAsync(Ct);
    }
}
