using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#663: Zwei Geräte (je ein langlebiger Kontext) tragen Ergebnisse derselben Runde ein. Unabhängige
/// Eingaben dürfen einander nicht stören. <c>a</c> ist das andere Gerät, <c>b</c> das eigene mit bereits geladener
/// Runde.</summary>
public sealed class GleichzeitigeEingabePostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int RUNDE = 1;
    private const int X = 1;
    private const int Y = 10;
    private const int Z = 11;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Aendern_eines_anderen_Spiels_stoert_nicht()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await SetzenAsync(X, 4);

        await repoB.AlleNachRundeAsync(RUNDE, Ct);
        await repoB.ErgebnisSetzenAsync(Y, Ergebnis(2), [Tor()], [], Ct);

        await ToreSollenSeinAsync((X, 4), (Y, 2));
    }

    [Fact]
    public async Task Zuruecksetzen_und_Neueingabe_eines_anderen_Spiels_stoert_nicht()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await using (var a = datenbank.NeuerContext())
            await new SpielRepository(a).ErgebnisseLoeschenAsync([X], Ct);
        await SetzenAsync(X, 4);

        await repoB.AlleNachRundeAsync(RUNDE, Ct);
        await repoB.ErgebnisSetzenAsync(Y, Ergebnis(2), [Tor()], [], Ct);

        await ToreSollenSeinAsync((X, 4), (Y, 2));
    }

    [Fact]
    public async Task Ersetzte_Ereignisse_eines_anderen_Spiels_stoeren_nicht()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachInstanzMitEreignissenAsync(RuecknahmeTestdaten.INSTANZ, Ct);

        await SetzenAsync(X, 4);

        await repoB.AlleNachInstanzMitEreignissenAsync(RuecknahmeTestdaten.INSTANZ, Ct);
        await repoB.ErgebnisSetzenAsync(Y, Ergebnis(2), [Tor()], [], Ct);

        await ToreSollenSeinAsync((X, 4), (Y, 2));
    }

    // Npgsql lässt die Id vorgemerkter Spiele bis zum Speichern auf 0 – InMemory vergibt sie sofort.
    [Fact]
    public async Task Laden_mit_mehreren_vorgemerkten_neuen_Spielen_wirft_nicht()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        b.Spiele.AddRange(new Spiel { TurnierRundeId = RUNDE }, new Spiel { TurnierRundeId = RUNDE });

        var laden = () => new SpielRepository(b).AlleNachRundeAsync(RUNDE, Ct);

        await laden.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Runde_zuruecksetzen_nach_fremder_Aenderung_gelingt()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachInstanzMitEreignissenAsync(RuecknahmeTestdaten.INSTANZ, Ct);

        await SetzenAsync(X, 4);

        await repoB.ErgebnisseLoeschenAsync([X, Y, Z], Ct);

        await using var neu = datenbank.NeuerContext();
        (await neu.SpielErgebnisse.CountAsync(Ct)).Should().Be(0);
        (await neu.SpielEreignisse.CountAsync(Ct)).Should().Be(0);
    }

    [Fact]
    public async Task Neueingabe_nach_fremdem_Zuruecksetzen_setzt_den_Status()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await using (var a = datenbank.NeuerContext())
            await new SpielRepository(a).ErgebnisseLoeschenAsync([X], Ct);
        await repoB.ErgebnisSetzenAsync(X, Ergebnis(2), [], [], Ct);

        await StatusSollSeinAsync(X, SpielStatus.Abgeschlossen);
    }

    [Fact]
    public async Task Zuruecksetzen_eines_fremden_Ergebnisses_setzt_den_Status()
    {
        await NeuAnlegenAsync();
        await using (var vorher = datenbank.NeuerContext())
            await new SpielRepository(vorher).ErgebnisseLoeschenAsync([X], Ct);
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await SetzenAsync(X, 4);
        await repoB.ErgebnisseLoeschenAsync([X], Ct);

        await StatusSollSeinAsync(X, SpielStatus.Geplant);
    }

    [Fact]
    public async Task Turnierbaum_laden_laesst_Ergebnisse_ausserhalb_des_Baums_stehen()
    {
        await NeuAnlegenAsync();
        await using var context = datenbank.NeuerContext();
        var spiele = await new SpielRepository(context).AlleNachRundeAsync(RUNDE, Ct);

        await new TurnierBaumRepository(context).FindenNachInstanzMitKnotenAsync(RuecknahmeTestdaten.INSTANZ, Ct);

        spiele.Should().OnlyContain(s => s.Ergebnis != null);
    }

    // ── Fremde Änderungen beim Neuladen (#803) ────────────────────────

    [Theory]
    [InlineData("Runde")]
    [InlineData("Instanz")]
    [InlineData("Mannschaft")]
    [InlineData("Id")]
    public async Task Neuladen_zeigt_ein_fremd_eingetragenes_Spiel_als_abgeschlossen(string weg)
    {
        await NeuAnlegenAsync();
        await LoeschenDurchAnderesGeraetAsync(X);
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await LadenAsync(repoB, weg);

        await SetzenAsync(X, 4);
        var spiel = await LadenAsync(repoB, weg);

        spiel.Status.Should().Be(SpielStatus.Abgeschlossen);
        spiel.Ergebnis!.HeimToreRegulaer.Should().Be(4);
    }

    [Fact]
    public async Task Neuladen_zeigt_ein_fremd_geloeschtes_Ergebnis_als_geplant()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await LoeschenDurchAnderesGeraetAsync(Y);
        var spiel = (await repoB.AlleNachRundeAsync(RUNDE, Ct)).Single(s => s.Id == Y);

        spiel.Status.Should().Be(SpielStatus.Geplant);
        spiel.Ergebnis.Should().BeNull();
    }

    [Fact]
    public async Task Neuladen_zeigt_fremd_geaenderte_Mannschaften_und_Platzhalter()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        await KorrigierenDurchAnderesGeraetAsync(new(Z, null, "Sieger Spiel 1", 3, null));
        var spiel = (await repoB.AlleNachRundeAsync(RUNDE, Ct)).Single(s => s.Id == Z);

        spiel.HeimMannschaft.Should().BeNull();
        spiel.HeimPlatzhalterName.Should().Be("Sieger Spiel 1");
        spiel.AuswaertsMannschaft!.Id.Should().Be(3);

        await KorrigierenDurchAnderesGeraetAsync(new(Z, 3, null, 1, null));
        spiel = (await repoB.AlleNachRundeAsync(RUNDE, Ct)).Single(s => s.Id == Z);

        spiel.HeimMannschaft!.Name.Should().Be("FC 3");
        spiel.HeimPlatzhalterName.Should().BeNull();
        spiel.AuswaertsMannschaft!.Id.Should().Be(1);
    }

    [Fact]
    public async Task Neuladen_laesst_eigene_ungespeicherte_Aenderungen_stehen()
    {
        await NeuAnlegenAsync();
        await using var b = datenbank.NeuerContext();
        var repoB = new SpielRepository(b);
        var spiel = (await repoB.AlleNachRundeAsync(RUNDE, Ct)).Single(s => s.Id == Y);
        spiel.Datum = new DateOnly(2026, 6, 11);

        await SetzenAsync(Y, 4);
        await repoB.AlleNachRundeAsync(RUNDE, Ct);

        spiel.Datum.Should().Be(new DateOnly(2026, 6, 11));
        spiel.Ergebnis!.HeimToreRegulaer.Should().Be(4);
    }

    private static async Task<Spiel> LadenAsync(SpielRepository repo, string weg) => weg switch
    {
        "Runde" => (await repo.AlleNachRundeAsync(RUNDE, Ct)).Single(s => s.Id == X),
        "Instanz" => (await repo.AlleNachInstanzAsync(RuecknahmeTestdaten.INSTANZ, Ct)).Single(s => s.Id == X),
        "Mannschaft" => (await repo.AlleNachMannschaftAsync(RuecknahmeTestdaten.INSTANZ, 1, Ct)).Single(s => s.Id == X),
        _ => (await repo.FindenNachIdMitErgebnisAsync(X, Ct))!,
    };

    private async Task LoeschenDurchAnderesGeraetAsync(int spielId)
    {
        await using var a = datenbank.NeuerContext();
        await new SpielRepository(a).ErgebnisseLoeschenAsync([spielId], Ct);
    }

    private async Task KorrigierenDurchAnderesGeraetAsync(PlatzhalterKorrektur korrektur)
    {
        await using var a = datenbank.NeuerContext();
        await new SpielRepository(a).PlatzhalterKorrigierenAsync([korrektur], Ct);
    }

    private async Task StatusSollSeinAsync(int spielId, SpielStatus erwartet)
    {
        await using var neu = datenbank.NeuerContext();
        (await neu.Spiele.SingleAsync(s => s.Id == spielId, Ct)).Status.Should().Be(erwartet);
    }

    [Fact]
    public async Task Viele_parallele_Eingaben_laufen_ohne_Fehler()
    {
        const int GERAETE = 4;
        const int SPIELE_JE_GERAET = 5;
        const int DURCHLAEUFE = 10;
        await NeuAnlegenAsync();
        var spiele = Enumerable.Range(100, GERAETE * SPIELE_JE_GERAET).ToList();
        await using (var anlegen = datenbank.NeuerContext())
        {
            anlegen.Spiele.AddRange(spiele.Select(NeuesSpiel));
            await anlegen.SaveChangesAsync(Ct);
        }

        await Task.WhenAll(spiele.Chunk(SPIELE_JE_GERAET).Select(eigene => Task.Run(async () =>
        {
            await using var context = datenbank.NeuerContext();
            var repo = new SpielRepository(context);
            for (int durchlauf = 0; durchlauf < DURCHLAEUFE; durchlauf++)
                foreach (var id in eigene)
                {
                    await repo.AlleNachRundeAsync(RUNDE, Ct);
                    await repo.ErgebnisSetzenAsync(id, Ergebnis(durchlauf), [Tor()], [], Ct);
                }
        }, Ct)));

        await using var neu = datenbank.NeuerContext();
        (await neu.SpielErgebnisse.CountAsync(e => e.SpielId >= 100 && e.HeimToreRegulaer == DURCHLAEUFE - 1, Ct))
            .Should().Be(spiele.Count);
    }

    private static SpielErgebnis Ergebnis(int heimTore) => new() { HeimToreRegulaer = heimTore };

    private static SpielEreignis Tor() => new() { Minute = 5, MannschaftId = 1 };

    private static Spiel NeuesSpiel(int id) => new()
    {
        Id = id, TurnierInstanzId = RuecknahmeTestdaten.INSTANZ, TurnierRundeId = RUNDE, Spielnummer = id,
        HeimMannschaftId = 1, AuswaertsMannschaftId = 2,
    };

    private async Task SetzenAsync(int spielId, int heimTore)
    {
        await using var a = datenbank.NeuerContext();
        await new SpielRepository(a).ErgebnisSetzenAsync(spielId, Ergebnis(heimTore), [Tor()], [], Ct);
    }

    private async Task ToreSollenSeinAsync(params (int SpielId, int HeimTore)[] erwartet)
    {
        await using var neu = datenbank.NeuerContext();
        foreach (var (spielId, heimTore) in erwartet)
            (await neu.SpielErgebnisse.SingleAsync(e => e.SpielId == spielId, Ct)).HeimToreRegulaer.Should().Be(heimTore);
    }

    /// <summary>Das Turnier der Rücknahme-Tests, in Runde 1 um die Spiele Y und Z mit Ergebnis ergänzt.</summary>
    private async Task NeuAnlegenAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using var context = datenbank.NeuerContext();
        var tabellen = context.Model.GetEntityTypes().Select(t => $"\"{t.GetTableName()}\"").Distinct();
        var sql = $"TRUNCATE {string.Join(", ", tabellen)} RESTART IDENTITY CASCADE";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
        await RuecknahmeTestdaten.AnlegenAsync(context);
        foreach (int id in new[] { Y, Z })
        {
            var spiel = NeuesSpiel(id);
            spiel.Status = SpielStatus.Abgeschlossen;
            spiel.Ergebnis = Ergebnis(1);
            spiel.Ereignisse = [Tor()];
            context.Spiele.Add(spiel);
        }
        await context.SaveChangesAsync(Ct);
        // Die festen Ids der Testdaten rücken die Sequenzen nicht nach.
        await context.Database.ExecuteSqlRawAsync(
            """
            SELECT setval(pg_get_serial_sequence('"SpielErgebnisse"', 'Id'), 1000),
                   setval(pg_get_serial_sequence('"SpielEreignisse"', 'Id'), 1000)
            """, Ct);
    }
}
