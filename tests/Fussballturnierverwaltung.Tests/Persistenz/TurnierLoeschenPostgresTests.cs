using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Turnier löschen, während seine per Hin- und Quellspiel verbundenen Spiele geladen sind (#739). Fehler
/// mittendrin prüft <see cref="LoeschenAtomarPostgresTests"/>.</summary>
public sealed class TurnierLoeschenPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<int> TurnierAnlegenAsync()
    {
        await using var context = datenbank.NeuerContext();
        var turnier = new TurnierInstanz { Name = "Löschprobe", SaisonOderJahr = "2026" };
        var runde = new TurnierRunde { TurnierInstanz = turnier, Name = "Runde 1", Reihenfolge = 1 };
        var hinspiel = new Spiel
        {
            TurnierInstanz = turnier, TurnierRunde = runde, Spielnummer = 1, Ergebnis = new SpielErgebnis { HeimToreRegulaer = 1 },
            Ereignisse = [new SpielEreignis { Minute = 10 }],
        };
        var rueckspiel = new Spiel { TurnierInstanz = turnier, TurnierRunde = runde, Spielnummer = 2, Hinspiel = hinspiel };
        context.Add(new Spiel { TurnierInstanz = turnier, TurnierRunde = runde, Spielnummer = 3, HeimQuellSpiel = rueckspiel });
        await context.SaveChangesAsync(Ct);
        return turnier.Id;
    }

    private static Task<TurnierInstanz> MitSpielenLadenAsync(TurnierverwaltungDbContext context, int id)
        => context.TurnierInstanzen
            .Include(t => t.Runden)
            .Include(t => t.Spiele).ThenInclude(s => s.Ergebnis)
            .Include(t => t.Spiele).ThenInclude(s => s.Ereignisse)
            .AsSplitQuery()
            .SingleAsync(t => t.Id == id, Ct);

    [Fact]
    public async Task Loeschen_gelingt_auch_mit_geladenen_Spielen()
    {
        datenbank.VerfuegbarOderUeberspringen();
        int id = await TurnierAnlegenAsync();
        await using var context = datenbank.NeuerContext();
        await MitSpielenLadenAsync(context, id);

        await new TurnierInstanzRepository(context).LoeschenMitSpielen(id, Ct);

        await using var neu = datenbank.NeuerContext();
        (await neu.TurnierInstanzen.AnyAsync(t => t.Id == id, Ct)).Should().BeFalse();
        context.ChangeTracker.Entries().Should().BeEmpty();
    }
}
