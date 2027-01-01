using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#551 K10: Bestehende Vorlagen und Turniere der vier Klubwettbewerbe wechseln die Kategorie. Eigene Klasse, weil sie
/// die Datenbank ihrer Vorrichtung zurückdreht.</summary>
public sealed class KategorieKlubwettbewerbMigrationTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const string VORHER = "Protokollangaben";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Klubwettbewerbe_wechseln_die_Kategorie_andere_bleiben()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using (var context = datenbank.NeuerContext())
        {
            await context.GetService<IMigrator>().MigrateAsync(VORHER, Ct);
            context.AddRange(
                Turnier("UEFA Champions League", TurnierKategorie.Vereinspokal, TurnierStatus.Vorlage),
                Turnier("UEFA Europa League 2026/27", TurnierKategorie.Vereinspokal),
                Turnier("UEFA Conference League", TurnierKategorie.Vereinspokal),
                Turnier("FIFA Klub-WM 2025", TurnierKategorie.Weltmeisterschaft),
                Turnier("DFB-Pokal", TurnierKategorie.Vereinspokal),
                Turnier("FIFA WM", TurnierKategorie.Weltmeisterschaft),
                Turnier("UEFA Champions League der Freunde", TurnierKategorie.Benutzerdefiniert));
            await context.SaveChangesAsync(Ct);

            await context.Database.MigrateAsync(Ct);
        }

        await using var neu = datenbank.NeuerContext();
        (await neu.TurnierInstanzen.OrderBy(t => t.Id).Select(t => t.Kategorie).ToListAsync(Ct)).Should().Equal(
            TurnierKategorie.Klubwettbewerb, TurnierKategorie.Klubwettbewerb, TurnierKategorie.Klubwettbewerb,
            TurnierKategorie.Klubwettbewerb, TurnierKategorie.Vereinspokal, TurnierKategorie.Weltmeisterschaft,
            TurnierKategorie.Benutzerdefiniert);
    }

    private static TurnierInstanz Turnier(string name, TurnierKategorie kategorie, TurnierStatus status = TurnierStatus.Geplant) =>
        new() { Name = name, Kategorie = kategorie, Status = status };
}
