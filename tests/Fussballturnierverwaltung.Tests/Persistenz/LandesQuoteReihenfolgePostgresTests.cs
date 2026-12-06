using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#749: Die Landes-Quoten kommen in fester Reihenfolge aus der Datenbank (Land, Ligakontingente nach
/// Spielklasse und ab Platz, Pokalsieger zuletzt), egal in welcher Reihenfolge und wie oft sie geschrieben wurden.
/// Braucht PostgreSQL: InMemory sortiert NULL anders und kennt keine physische Zeilenreihenfolge.</summary>
public sealed class LandesQuoteReihenfolgePostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int INSTANZ = RuecknahmeTestdaten.INSTANZ;
    private const int WIEDERHOLUNGEN = 20;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static LandesQuote Quote(int landId, int? spielklasse, int? abPlatz, bool pokalsieger = false) => new()
    {
        TurnierInstanzId = INSTANZ, LandId = landId, Anzahl = 1, Spielklasse = spielklasse, AbPlatz = abPlatz, Pokalsieger = pokalsieger,
    };

    private static readonly (int Land, int? Klasse, int? Platz, bool Pokal)[] ERWARTET =
    [
        (1, 1, 1, false), (1, 1, 5, false), (1, 2, 1, false), (1, null, 3, true), (2, 1, 1, false),
    ];

    [Theory]
    [InlineData("aufsteigend")]
    [InlineData("absteigend")]
    [InlineData("Pokalsieger zuerst")]
    public async Task Quoten_stehen_in_fester_Reihenfolge_egal_wie_sie_gespeichert_wurden(string speicherfolge)
    {
        datenbank.VerfuegbarOderUeberspringen();
        await NeuAnlegenAsync();
        var quoten = ERWARTET.Select(e => Quote(e.Land, e.Klasse, e.Platz, e.Pokal)).ToList();
        IEnumerable<LandesQuote> folge = speicherfolge switch
        {
            "absteigend" => quoten.AsEnumerable().Reverse(),
            "Pokalsieger zuerst" => quoten.OrderByDescending(q => q.Pokalsieger),
            _ => quoten,
        };
        await using (var context = datenbank.NeuerContext())
        {
            // Jede Quote in einem eigenen Speichervorgang, danach die erste noch einmal ändern: Die neue Zeilenversion
            // liegt in PostgreSQL hinter den anderen, die Datenbank liefert sie ohne festen Schlüssel dann zuletzt.
            foreach (var quote in folge) { context.LandesQuoten.Add(quote); await context.SaveChangesAsync(Ct); }
            folge.First().Anzahl = 2;
            await context.SaveChangesAsync(Ct);
        }

        for (int i = 0; i < WIEDERHOLUNGEN; i++)
            (await GeladenAsync()).Should().Equal(ERWARTET, $"die Reihenfolge ist in Durchlauf {i + 1} die gleiche");
    }

    private async Task<List<(int, int?, int?, bool)>> GeladenAsync()
    {
        await using var context = datenbank.NeuerContext();
        var geladen = await new LandesQuoteRepository(context).AlleNachTurnierInstanzIdAsync(INSTANZ, Ct);
        return [.. geladen.Select(q => (q.LandId, q.Spielklasse, q.AbPlatz, q.Pokalsieger))];
    }

    private async Task NeuAnlegenAsync()
    {
        await using var context = datenbank.NeuerContext();
        var tabellen = context.Model.GetEntityTypes().Select(t => $"\"{t.GetTableName()}\"").Distinct();
        var sql = $"TRUNCATE {string.Join(", ", tabellen)} RESTART IDENTITY CASCADE";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
        await RuecknahmeTestdaten.AnlegenAsync(context);
        await context.LandesQuoten.ExecuteDeleteAsync(Ct);
    }
}
