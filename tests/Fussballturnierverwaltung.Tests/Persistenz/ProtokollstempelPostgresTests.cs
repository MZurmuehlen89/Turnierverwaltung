using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Tests.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#660 K6: Auch wenn ein angemeldeter Benutzer die Wartung auslöst, ist der Seed von niemandem angelegt.</summary>
public sealed class ProtokollstempelPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seed_TraegtDasDatumDerEinrichtung_OhneBenutzer()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using var umgebung = WebUmgebung.AufPostgres(datenbank);
        await using var sitzung = umgebung.SitzungOeffnen();
        var beginn = DateTime.UtcNow.AddMinutes(-1);

        await sitzung.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync(Ct);

        var context = sitzung.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        await NurDatiertAsync(context.Verbaende, beginn);
        await NurDatiertAsync(context.Laender, beginn);
        await NurDatiertAsync(context.Mannschaften, beginn);
        await NurDatiertAsync(context.Regelwerke, beginn);
        await NurDatiertAsync(context.Ranglisten, beginn);
        await NurDatiertAsync(context.TurnierInstanzen, beginn);
    }

    private static async Task NurDatiertAsync<T>(IQueryable<T> menge, DateTime beginn) where T : ProtokollierteEntitaet
    {
        (await menge.CountAsync(Ct)).Should().BePositive(typeof(T).Name);
        (await menge.CountAsync(e => e.AngelegtAm == null || e.AngelegtAm < beginn
                || e.AngelegtVonNummer != null || e.GeaendertAm != null || e.GeaendertVonNummer != null, Ct))
            .Should().Be(0, typeof(T).Name);
    }
}
