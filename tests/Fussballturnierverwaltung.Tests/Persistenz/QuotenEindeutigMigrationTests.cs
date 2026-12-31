using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#866 K2b: Doppelte Quoten einer alten Datenbank räumt die Migration auf. Eigene Klasse, weil sie die Datenbank
/// ihrer Vorrichtung zurückdreht.</summary>
public sealed class QuotenEindeutigMigrationTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const string VORHER = "TurnierFuerAlleSichtbar";
    private const int TURNIER = 1;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Doppelte_Quoten_behalten_die_zuletzt_angelegte_und_lassen_sich_wieder_speichern()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using (var context = datenbank.NeuerContext())
        {
            // Stammdaten vor dem Zurückdrehen: Das heutige Modell speichert sie nur in den heutigen Stand.
            QuotenStammdaten.Anlegen(context, TURNIER);
            await context.SaveChangesAsync(Ct);
            await context.GetService<IMigrator>().MigrateAsync(VORHER, Ct);
            // Land 1: zweimal das ganze Land (NULL gilt als gleich), dazu zwei andere Kontingente
            context.AddRange(
                Land(1, 1, anzahl: 1), Land(2, 1, anzahl: 2), Land(3, 1, anzahl: 3, spielklasse: 1), Land(4, 1, anzahl: 1, pokalsieger: true),
                Verband(1, 1, anzahl: 1), Verband(2, 1, anzahl: 4), Verband(3, 2, anzahl: 5));
            await context.SaveChangesAsync(Ct);

            await context.Database.MigrateAsync(Ct);
        }

        await using var neu = datenbank.NeuerContext();
        (await neu.LandesQuoten.OrderBy(q => q.Id).Select(q => q.Id).ToListAsync(Ct)).Should().Equal(2, 3, 4);
        (await neu.VerbandsQuoten.OrderBy(q => q.Id).Select(q => q.Id).ToListAsync(Ct)).Should().Equal(2, 3);

        await new LandesQuoteRepository(neu).QuotenErsetzenAsync(TURNIER, [new() { TurnierInstanzId = TURNIER, LandId = 1, Anzahl = 7 }], Ct);
        (await neu.LandesQuoten.SingleAsync(Ct)).Anzahl.Should().Be(7);
    }

    private static LandesQuote Land(int id, int land, int anzahl, int? spielklasse = null, bool pokalsieger = false) => new()
    {
        Id = id, TurnierInstanzId = TURNIER, LandId = land, Anzahl = anzahl, Spielklasse = spielklasse, Pokalsieger = pokalsieger,
    };

    private static VerbandsQuote Verband(int id, int verband, int anzahl) =>
        new() { Id = id, TurnierInstanzId = TURNIER, VerbandId = verband, Anzahl = anzahl };
}
