using FluentAssertions;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Simulation;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#740: Zusammengehörende Daten der Dienste landen im selben Speichervorgang. Jeder Test lässt nacheinander
/// jeden Speichervorgang scheitern, bis ein Durchlauf ohne Fehler bleibt.</summary>
public class VorgaengeAtomarTests
{
    private const int MAX_VORGAENGE = 20;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public Task K5_Hinspiele_gibt_es_nie_ohne_Rueckspiele() => JedenVorgangScheiternLassenAsync(
        async c =>
        {
            var runde = await c.TurnierRunden.SingleAsync(r => r.Id == 3, Ct);
            runde.MitRueckspiel = true;
            runde.EingangsMannschaftsanzahl = 2;
        },
        c => new SpielplanDienste(c).Spielplan.GenerierenAsync(3, [1, 2], Ct),
        async (c, gelungen) =>
        {
            var spiele = await c.Spiele.Where(s => s.TurnierRundeId == 3).ToListAsync(Ct);
            var hinspielIds = spiele.Where(s => !s.IstRueckspiel).Select(s => (int?)s.Id);
            spiele.Where(s => s.IstRueckspiel).Select(s => s.HinspielId).Should().BeEquivalentTo(hinspielIds);
            if (gelungen) spiele.Should().HaveCount(2);
        });

    [Fact]
    public Task K6_Simuliertes_Ergebnis_gibt_es_nie_ohne_Ereignisse() => JedenVorgangScheiternLassenAsync(
        async c => (await c.Spiele.SingleAsync(s => s.Id == 2, Ct)).AuswaertsMannschaftId = 2,
        c => SimulationsDienste.Service(c, new Zufallsquelle(4711)).SpielSimulierenAsync(2, new Random(1), Ct),
        async (c, gelungen) =>
        {
            var spiel = await c.Spiele.Include(s => s.Ergebnis).Include(s => s.Ereignisse).SingleAsync(s => s.Id == 2, Ct);
            (spiel.Ereignisse.Count > 0).Should().Be(spiel.Ergebnis is not null);
            if (gelungen) spiel.Ergebnis.Should().NotBeNull();
        });

    [Fact]
    public Task K7_Rueckspiel_Ergebnis_geht_nur_zusammen_mit_dem_neuen_Hinspiel_Ergebnis_verloren() => JedenVorgangScheiternLassenAsync(
        async c =>
        {
            (await c.TurnierRunden.SingleAsync(r => r.Id == 1, Ct)).MitRueckspiel = true;
            c.Spiele.Add(new Spiel
            {
                Id = 3, TurnierInstanzId = RuecknahmeTestdaten.INSTANZ, TurnierRundeId = 1, Spielnummer = 3, IstRueckspiel = true,
                HinspielId = 1, HeimMannschaftId = 2, AuswaertsMannschaftId = 1, Status = SpielStatus.Abgeschlossen,
                Ergebnis = new SpielErgebnis { HeimToreRegulaer = 3, SiegerMannschaftId = 2 },
            });
        },
        c =>
        {
            var dienste = new SpielplanDienste(c);
            return new SpielErgebnisService(new SpielRepository(c), new SpielErgebnisValidator(), dienste.Aufloesung, dienste.Kaskade,
                    TestRechte.Host(), new Ablaufsperre(c), dienste.Entscheidungsspiele,
                    NullLogger<SpielErgebnisService>.Instance)
                .ErgebnisErfassenAsync(1, new ErgebnisErfassenEingabe(4, 0, EntscheidungArt.RegulaereSpielzeit), Ct);
        },
        async (c, gelungen) =>
        {
            var hinspiel = await c.Spiele.Include(s => s.Ergebnis).SingleAsync(s => s.Id == 1, Ct);
            var rueckspiel = await c.Spiele.Include(s => s.Ergebnis).SingleAsync(s => s.Id == 3, Ct);
            bool neu = hinspiel.Ergebnis!.HeimToreRegulaer == 4;
            (rueckspiel.Ergebnis is null).Should().Be(neu);
            rueckspiel.Status.Should().Be(neu ? SpielStatus.Geplant : SpielStatus.Abgeschlossen);
            if (gelungen) neu.Should().BeTrue();
        });

    /// <summary>Der Neuaufbau ist bewusst nicht atomar: Ein halber Baum weicht vom Plan ab und wird ersetzt.</summary>
    [Fact]
    public async Task K8_Halb_aufgebauter_Turnierbaum_ist_nach_dem_naechsten_Aufbau_vollstaendig()
    {
        List<string>? vollstaendig = null;
        await JedenVorgangScheiternLassenAsync(
            async c =>
            {
                (await c.TurnierRunden.SingleAsync(r => r.Id == 3, Ct)).Rundenart = Rundenart.Liga; // hat keine Spiele
                foreach (var knoten in await c.TurnierBaumKnotenMenge.ToListAsync(Ct)) knoten.ElternKnotenId = null;
            },
            c => BaumService(c).GenerierenAsync(RuecknahmeTestdaten.INSTANZ, Ct),
            async (c, _) =>
            {
                await BaumService(c).GenerierenAsync(RuecknahmeTestdaten.INSTANZ, Ct);
                var aufbau = await BaumAufbauAsync(c);
                vollstaendig ??= aufbau;
                aufbau.Should().Equal(vollstaendig);
            });

        vollstaendig.Should().Contain("Wurzel: Spiel 2").And.Contain("Spiel 1 unter Spiel 2");
    }

    private static TurnierBaumService BaumService(TurnierverwaltungDbContext context) => new(
        new TurnierBaumRepository(context), new TurnierInstanzRepository(context), new SpielRepository(context),
        new SpielplanDienste(context).Quellverknuepfung, new HostBenutzer(),
        NullLogger<TurnierBaumService>.Instance);

    private static async Task<List<string>> BaumAufbauAsync(TurnierverwaltungDbContext context)
    {
        var baum = await context.TurnierBaeume.AsNoTracking().Include(b => b.Knoten).SingleAsync(Ct);
        var spielJeKnoten = baum.Knoten.ToDictionary(k => k.Id, k => k.SpielId);
        return
        [
            $"Wurzel: Spiel {spielJeKnoten[baum.WurzelKnotenId!.Value]}",
            .. baum.Knoten.Where(k => k.ElternKnotenId is not null)
                .Select(k => $"Spiel {k.SpielId} unter Spiel {spielJeKnoten[k.ElternKnotenId!.Value]}").Order(),
        ];
    }

    /// <param name="vorbereiten">Ändert die Testdaten; gespeichert wird danach.</param>
    /// <param name="pruefen">Prüft nach jedem Durchlauf den Datenbankstand in einem frischen Kontext; der Wahrheitswert
    /// sagt, ob der Vorgang ohne Fehler durchlief.</param>
    private static async Task JedenVorgangScheiternLassenAsync(
        Func<TurnierverwaltungDbContext, Task> vorbereiten,
        Func<TurnierverwaltungDbContext, Task> vorgang,
        Func<TurnierverwaltungDbContext, bool, Task> pruefen)
    {
        for (int nummer = 1; nummer <= MAX_VORGAENGE; nummer++)
        {
            var datenbank = Guid.NewGuid().ToString();
            await using (var anlegen = NeuerContext(datenbank))
            {
                await RuecknahmeTestdaten.AnlegenAsync(anlegen);
                await vorbereiten(anlegen);
                await anlegen.SaveChangesAsync(Ct);
            }

            var fehler = new SpeicherFehler();
            await using var context = NeuerContext(datenbank, fehler);
            fehler.Ausloesen(nummer);
            var ausnahme = await Record.ExceptionAsync(() => vorgang(context));
            if (ausnahme is not null) ausnahme.Message.Should().Be(SpeicherFehler.MELDUNG);

            await using var neu = NeuerContext(datenbank);
            await pruefen(neu, ausnahme is null);
            if (ausnahme is not null) continue;
            nummer.Should().BeGreaterThan(1, "der Vorgang muss mindestens einmal speichern");
            return;
        }
        Assert.Fail($"Nach {MAX_VORGAENGE} Speichervorgängen noch kein Durchlauf ohne Fehler.");
    }

    private static TurnierverwaltungDbContext NeuerContext(string datenbank, SpeicherFehler? fehler = null)
    {
        var optionen = new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseInMemoryDatabase(datenbank);
        if (fehler is not null) optionen.AddInterceptors(fehler);
        return new TurnierverwaltungDbContext(optionen.Options);
    }
}
