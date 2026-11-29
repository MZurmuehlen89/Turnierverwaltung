using FluentAssertions;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#740: Mehrschrittiges Löschen gelingt ganz oder gar nicht. Der Fehler wird nacheinander bei jedem
/// Schreibschritt (Befehl oder Commit) ausgelöst, bis ein Durchlauf ohne Fehler bleibt.</summary>
public sealed class LoeschenAtomarPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int MAX_SCHRITTE = 30;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Turnier_loeschen(bool allesGeladen)
    {
        await JedenSchrittScheiternLassenAsync(allesGeladen,
            c => new TurnierInstanzRepository(c).LoeschenMitSpielen(RuecknahmeTestdaten.INSTANZ, Ct));

        await using var neu = datenbank.NeuerContext();
        (await neu.TurnierInstanzen.AnyAsync(Ct)).Should().BeFalse();
        (await neu.TurnierBaeume.AnyAsync(Ct)).Should().BeFalse();
        (await neu.Spiele.AnyAsync(Ct)).Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Spielplan_der_Runde_loeschen(bool allesGeladen)
    {
        await JedenSchrittScheiternLassenAsync(allesGeladen,
            c => new SpielRepository(c).AlleNachRundeLoeschenAsync(1, Ct));

        await using var neu = datenbank.NeuerContext();
        (await neu.Spiele.SingleAsync(Ct)).HeimQuellSpielId.Should().BeNull("das Spiel der Folgerunde bleibt ohne Quelle");
        (await neu.TurnierBaumKnotenMenge.CountAsync(k => k.SpielId == null, Ct)).Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Turnierbaum_loeschen(bool allesGeladen)
    {
        await JedenSchrittScheiternLassenAsync(allesGeladen,
            c => new TurnierBaumRepository(c).LoeschenMitKnotenAsync(RuecknahmeTestdaten.BAUM, Ct));

        await using var neu = datenbank.NeuerContext();
        (await neu.TurnierBaeume.AnyAsync(Ct)).Should().BeFalse();
        (await neu.Spiele.CountAsync(Ct)).Should().Be(2);
    }

    /// <summary>Nach jedem Fehler ist die Datenbank unverändert, im Kontext nichts offen, und der Speicherstand
    /// entspricht der Datenbank; Letzteres gilt auch nach dem gelungenen letzten Durchlauf.</summary>
    private async Task JedenSchrittScheiternLassenAsync(bool allesGeladen, Func<TurnierverwaltungDbContext, Task> vorgang)
    {
        datenbank.VerfuegbarOderUeberspringen();
        for (int schritt = 1; schritt <= MAX_SCHRITTE; schritt++)
        {
            await NeuAnlegenAsync();
            var vorher = await DatenbankAbbildAsync();
            var fehler = new SchreibFehler();
            await using var context = new TurnierverwaltungDbContext(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
                .UseNpgsql(datenbank.Verbindung).AddInterceptors(fehler).Options);
            if (allesGeladen) await Objektnetz.LadenAsync(context);

            fehler.Ausloesen(schritt);
            var ausnahme = await Record.ExceptionAsync(() => vorgang(context));
            fehler.Abschalten();

            if (ausnahme is not null)
            {
                ausnahme.ToString().Should().Contain(SchreibFehler.MELDUNG);
                (await DatenbankAbbildAsync()).Should().Equal(vorher, "Schritt {0} ist gescheitert", schritt);
            }
            (await context.SaveChangesAsync(Ct)).Should().Be(0, "nach Schritt {0} darf nichts offen sein", schritt);
            if (!allesGeladen) await Objektnetz.LadenAsync(context);
            Objektnetz.Abbild(context).Should().Equal(await DatenbankAbbildAsync(), "Schritt {0}", schritt);

            if (ausnahme is not null) continue;
            schritt.Should().BeGreaterThan(2, "es muss mehrere Schritte geben, an denen der Vorgang scheitern kann");
            return;
        }
        Assert.Fail($"Nach {MAX_SCHRITTE} Schritten noch kein Durchlauf ohne Fehler.");
    }

    private async Task NeuAnlegenAsync()
    {
        await using var context = datenbank.NeuerContext();
        var tabellen = context.Model.GetEntityTypes().Select(t => $"\"{t.GetTableName()}\"").Distinct();
        var sql = $"TRUNCATE {string.Join(", ", tabellen)} RESTART IDENTITY CASCADE";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
        await RuecknahmeTestdaten.AnlegenAsync(context);
    }

    private async Task<List<string>> DatenbankAbbildAsync()
    {
        await using var context = datenbank.NeuerContext();
        await Objektnetz.LadenAsync(context);
        return Objektnetz.Abbild(context);
    }
}
