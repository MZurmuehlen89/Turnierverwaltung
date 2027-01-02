using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#659: Woran das zweite Netz erkennt, zu welchem Turnier ein Datensatz gehört.</summary>
public class TurnierzugehoerigkeitTests
{
    private static readonly Type[] _ohneTurnier =
    [
        typeof(Verband), typeof(Land), typeof(Mannschaft), typeof(Benutzerkonto), typeof(Anmeldeeintrag),
        typeof(Regelwerk), typeof(PunkteRegel), typeof(EntscheidungsVerfahren),
        typeof(RankingRegel), typeof(RankingRegelSet), typeof(RankingRegelSetEintrag), typeof(Entscheidungsspielregel),
        typeof(Rangliste), typeof(RanglistenEintrag), typeof(LandRanglistenEintrag), typeof(RanglistenAbschnitt)
    ];

    [Fact]
    public void AllesAusserStammdatenUndBenutzern_GehoertZuEinemTurnier()
    {
        using var context = NeuerContext();

        context.Model.GetEntityTypes().Select(t => t.ClrType).Except(Turnierzugehoerigkeit.TurnierTypen(context.Model))
            .Should().BeEquivalentTo(_ohneTurnier, "nur sie sperrt das zweite Netz für jeden außer dem App-Administrator");
    }

    /// <summary>Ein neuer Fremdschlüssel in ein Turnier braucht eine Abfrage, die von dort zum Turnier führt.</summary>
    [Fact]
    public async Task JederWegInsTurnier_LaesstSichAusDerDatenbankErmitteln()
    {
        await using var context = NeuerContext();
        var typen = Turnierzugehoerigkeit.TurnierTypen(context.Model);
        var wege = context.Model.GetEntityTypes().Where(t => typen.Contains(t.ClrType))
            .SelectMany(t => t.GetForeignKeys()).Where(f => typen.Contains(f.PrincipalEntityType.ClrType) && f.PrincipalEntityType.ClrType != typeof(TurnierInstanz))
            .ToList();
        wege.Should().HaveCountGreaterThan(15);

        foreach (var weg in wege)
        {
            context.ChangeTracker.Clear();
            var eintrag = context.Entry(Activator.CreateInstance(weg.DeclaringEntityType.ClrType)!);
            eintrag.State = EntityState.Added;
            eintrag.Property(weg.Properties[0]).CurrentValue = 999;

            var ergebnis = await new Turnierzugehoerigkeit(context, [eintrag]).ErmittelnAsync([eintrag], TestContext.Current.CancellationToken);

            ergebnis.Single().Turniere.Should().Contain((int?)null, $"{weg} zeigt auf nichts");
        }
    }

    private static TurnierverwaltungDbContext NeuerContext() =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
