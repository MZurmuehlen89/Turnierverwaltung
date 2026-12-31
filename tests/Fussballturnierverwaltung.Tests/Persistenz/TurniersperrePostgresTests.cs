using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Web;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#659 K9 mit den Registrierungen der App gegen PostgreSQL: Das Netz unter den Diensten hält, auch wenn ein Dienst
/// seine Prüfung vergisst, und stört die erlaubten Abläufe nicht.</summary>
public sealed class TurniersperrePostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>, IAsyncLifetime
{
    private const int EIGENES = 1, FREMDES = 2, FUER_DEN_HELFER = 3, FUER_DEN_ADMINISTRATOR = 4;
    private const int KONTO = 1;

    /// <summary>Das fremde Turnier darf sie ansehen: Sonst fände schon die Abfrage nichts, und das Netz käme nicht zum Zug.</summary>
    private static readonly Benutzer _turnierleitung =
        ZugangsUmgebung.Mitglied((EIGENES, Benutzergruppe.Turnierleitung), (FREMDES, Benutzergruppe.Zuschauer));

    private WebUmgebung _umgebung = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        _umgebung = WebUmgebung.AufPostgres(datenbank);
        await using var sitzung = _umgebung.SitzungOeffnen();
        var context = Context(sitzung);
        if (await context.TurnierInstanzen.AnyAsync(Ct)) return;
        int[] turniere = [EIGENES, FREMDES, FUER_DEN_HELFER, FUER_DEN_ADMINISTRATOR];
        RechteUmgebung.Anlegen(context, turniere);
        context.Add(new Benutzerkonto { Id = KONTO, Name = "Bea" });
        await context.SaveChangesAsync(Ct);
        await RechteUmgebung.SpielplaeneErzeugenAsync(sitzung.ServiceProvider.GetRequiredService<SpielplanService>(), turniere);
    }

    public async ValueTask DisposeAsync()
    {
        if (_umgebung is not null) await _umgebung.DisposeAsync();
    }

    // ── Am Dienst vorbei ───────────────────────────

    private static readonly Dictionary<string, Func<TurnierverwaltungDbContext, Task>> _derTurnierleitungVerboten = new()
    {
        ["Stammdaten ändern"] = async c => (await c.Mannschaften.FirstAsync(Ct)).Name = "Geändert",
        ["Benutzer löschen"] = async c => c.Remove(await c.Benutzerkonten.SingleAsync(Ct)),
        ["Turnier anlegen"] = c => Hinzufuegen(c, new TurnierInstanz { Name = "Neu", SaisonOderJahr = "2027" }),
        ["Eigenes Turnier löschen"] = async c => c.Remove(await c.TurnierInstanzen.SingleAsync(t => t.Id == EIGENES, Ct)),
        ["Eigenes Turnier zur Vorlage machen"] = async c => (await c.TurnierInstanzen.SingleAsync(t => t.Id == EIGENES, Ct)).Status = TurnierStatus.Vorlage,
        ["Fremdes Turnier umbenennen"] = async c => (await c.TurnierInstanzen.SingleAsync(t => t.Id == FREMDES, Ct)).Name = "Geändert",
        ["Fremdes Spiel ändern"] = async c => (await SpielAsync(c, FREMDES)).Spielnummer = 99,
        ["Spiel eines unsichtbaren Turniers ändern"] = async c =>
            (await c.Spiele.IgnoreQueryFilters().FirstAsync(s => s.TurnierInstanzId == FUER_DEN_HELFER, Ct)).Spielnummer = 99,
        ["Eigenes Spiel in eine unsichtbare Runde stellen"] = async c =>
            (await SpielAsync(c, EIGENES)).TurnierRundeId = RechteUmgebung.Gruppenphase(FUER_DEN_HELFER),
        ["Fremdes Spiel ins eigene Turnier holen"] = async c => (await SpielAsync(c, FREMDES)).TurnierInstanzId = EIGENES,
        ["Eigenes Spiel in die fremde Runde stellen"] = async c => (await SpielAsync(c, EIGENES)).TurnierRundeId = RechteUmgebung.Gruppenphase(FREMDES),
        ["Ergebnis zu einem fremden Spiel, das nicht geladen ist"] = async c =>
            c.Add(new SpielErgebnis { SpielId = await c.Spiele.Where(s => s.TurnierInstanzId == FREMDES).MinAsync(s => s.Id, Ct) }),
        ["Turnierleitung zuordnen"] = c => Hinzufuegen(c, Zuordnung(EIGENES, Benutzergruppe.Turnierleitung)),
        ["Zuschauer im fremden Turnier zuordnen"] = c => Hinzufuegen(c, Zuordnung(FREMDES, Benutzergruppe.Zuschauer)),
    };

    public static TheoryData<string> DerTurnierleitungVerboten() => [.. _derTurnierleitungVerboten.Keys];

    [Theory]
    [MemberData(nameof(DerTurnierleitungVerboten))]
    public async Task Speichern_WeistAb_WasDieTurnierleitungNichtDarf(string aenderung)
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_turnierleitung);
        var context = Context(sitzung);
        await _derTurnierleitungVerboten[aenderung](context);

        await context.Invoking(c => c.SaveChangesAsync(Ct)).Should().ThrowAsync<KeinZugriffException>();
    }

    [Fact]
    public async Task Speichern_DerTurnierhelferAendertErgebnisse_AberNichtDasTurnier()
    {
        await using var sitzung = _umgebung.SitzungOeffnen(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, FREMDES));
        var context = Context(sitzung);
        var ergebnis = new SpielErgebnis { SpielId = await context.Spiele.Where(s => s.TurnierInstanzId == FREMDES).MaxAsync(s => s.Id, Ct) };

        context.Add(ergebnis);
        await context.SaveChangesAsync(Ct);
        context.Remove(ergebnis);
        await context.SaveChangesAsync(Ct);

        (await context.TurnierRunden.FirstAsync(r => r.TurnierInstanzId == FREMDES, Ct)).Name = "Geändert";
        await context.Invoking(c => c.SaveChangesAsync(Ct)).Should().ThrowAsync<KeinZugriffException>();
        context.ChangeTracker.Clear();
        context.Add(Zuordnung(FREMDES, Benutzergruppe.Zuschauer));
        await context.Invoking(c => c.SaveChangesAsync(Ct)).Should().ThrowAsync<KeinZugriffException>();
    }

    /// <summary>Auch im eigenen Turnier: Dem Befehl ist nicht anzusehen, welche Zeilen er trifft.</summary>
    [Fact]
    public async Task MassenaenderungOhneAngabeDesTurniers_IstGesperrt()
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_turnierleitung);
        var context = Context(sitzung);
        int vorher = await context.Spiele.CountAsync(Ct);

        await context.Invoking(c => c.Spiele.ExecuteDeleteAsync(Ct)).Should().ThrowAsync<KeinZugriffException>();
        await context.Invoking(c => c.Spiele.Where(s => s.TurnierInstanzId == EIGENES).ExecuteUpdateAsync(s => s.SetProperty(x => x.Spielnummer, 1), Ct))
            .Should().ThrowAsync<KeinZugriffException>();
        await context.Invoking(c => c.Database.ExecuteSqlAsync($"DELETE FROM \"Mannschaften\"", Ct)).Should().ThrowAsync<KeinZugriffException>();

        (await context.Spiele.CountAsync(Ct)).Should().Be(vorher);
    }

    [Fact]
    public async Task RundeLoeschen_ImFremdenTurnier_ScheitertAuchAmRepository()
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_turnierleitung);
        var repository = sitzung.ServiceProvider.GetRequiredService<ISpielRepository>();
        int fremdeRunde = RechteUmgebung.Gruppenphase(FREMDES);

        await repository.Invoking(r => r.AlleNachRundeLoeschenAsync(fremdeRunde, Ct)).Should().ThrowAsync<KeinZugriffException>();

        (await Context(sitzung).Spiele.CountAsync(s => s.TurnierRundeId == fremdeRunde, Ct)).Should().Be(12);
    }

    // ── Durch die Dienste ──────────────────────────

    /// <summary>Eine neue Auslosung vom Anlegen bis zum Spielplan, dann simulieren, wieder löschen und die Runden ändern.</summary>
    [Fact]
    public async Task Turnierleitung_FuehrtIhrTurnierDurch()
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_turnierleitung);
        var dienste = sitzung.ServiceProvider;
        var auslosungen = dienste.GetRequiredService<AuslosungService>();
        var spielplan = dienste.GetRequiredService<PlatzhalterKaskadeService>();
        int runde = RechteUmgebung.Gruppenphase(EIGENES);

        await spielplan.RundenSpielplanOhneKaskadeLoeschenAsync(runde, Ct);
        await auslosungen.LoeschenAsync(EIGENES * 10, Ct);
        var auslosung = await auslosungen.ErstellenAsync(new(EIGENES, runde, "Neu", Auslosungsart.NachToepfen, false), Ct);
        await auslosungen.LostoepfeSynchronisierenAsync(auslosung.Id, 4, Ct);
        var toepfe = await Context(sitzung).Lostoepfe.Where(l => l.AuslosungId == auslosung.Id).OrderBy(l => l.Reihenfolge).Select(l => l.Id).ToListAsync(Ct);
        for (int team = 1; team <= 8; team++)
            await auslosungen.MannschaftZuLostopfHinzufuegenAsync(auslosung.Id, toepfe[(team - 1) / 2], team, ct: Ct);
        var ergebnisse = await auslosungen.AusfuehrenAsync(auslosung.Id, ct: Ct);
        await spielplan.RundenSpielplanAusAuslosungErsetzenAsync(runde, ergebnisse, Ct);
        await spielplan.KaskadeAusloesenAsync(EIGENES, Ct);
        await dienste.GetRequiredService<SimulationsService>()
            .TurnierSimulierenAsync(EIGENES, SimulationsModus.AusfuehrlicheSimulation, ct: Ct);

        var context = Context(sitzung);
        (await context.Spiele.CountAsync(s => s.TurnierInstanzId == EIGENES && s.Ergebnis != null, Ct)).Should().BeGreaterThanOrEqualTo(14);

        await spielplan.RundenSpielplanOhneKaskadeLoeschenAsync(runde, Ct);
        await dienste.GetRequiredService<TurnierInstanzService>().RundenUndUebergaengeErsetzenAsync(EIGENES,
            [Runde("Vorrunde", Rundenart.Gruppenphase, 8, 4) with { GruppenAnzahl = 2 }, Runde("Halbfinale", Rundenart.KoRunde, 4, 2), Runde("Endspiel", Rundenart.Finale, 2, 1)],
            [new(1, 2, 1, 1, 2), new(1, 2, 2, 1, 2)], Ct);

        (await context.Uebergangsregeln.CountAsync(u => u.QuellRunde.TurnierInstanzId == EIGENES, Ct)).Should().Be(2);
    }

    [Fact]
    public async Task Turnierhelfer_TraegtErgebnisseEin_UndAllesZiehtNachWieBeimAppAdministrator()
    {
        await using (var sitzung = _umgebung.SitzungOeffnen())
            foreach (int turnier in new[] { FUER_DEN_HELFER, FUER_DEN_ADMINISTRATOR })
                await Turnierverlauf.HalbfinaleAnlegenAsync(sitzung.ServiceProvider.GetRequiredService, turnier);

        await using var administrator = _umgebung.SitzungOeffnen();
        await using var helfer = _umgebung.SitzungOeffnen(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, FUER_DEN_HELFER));
        var alsAdministrator = await Turnierverlauf.EintragenAsync(administrator.ServiceProvider.GetRequiredService, FUER_DEN_ADMINISTRATOR);
        var alsHelfer = await Turnierverlauf.EintragenAsync(helfer.ServiceProvider.GetRequiredService, FUER_DEN_HELFER);

        alsHelfer.Should().BeEquivalentTo(alsAdministrator, o => o.WithStrictOrdering());
        alsHelfer.Finale.Should().ContainSingle(p => p.Heim != null && p.Auswaerts != null);
    }

    [Fact]
    public async Task Turnierleitung_OrdnetHelferZu_UndDerAppAdministratorSchreibtUeberall()
    {
        await using (var sitzung = _umgebung.SitzungOeffnen(_turnierleitung))
        {
            var zuordnung = sitzung.ServiceProvider.GetRequiredService<TurnierzuordnungService>();
            await zuordnung.ZuordnenAsync([KONTO], [EIGENES], Benutzergruppe.Turnierhelfer, Ct);
            await zuordnung.EntfernenAsync(KONTO, EIGENES, Benutzergruppe.Turnierhelfer, Ct);
        }

        await using var administrator = _umgebung.SitzungOeffnen();
        (await Context(administrator).Mannschaften.ExecuteUpdateAsync(s => s.SetProperty(x => x.Kurzname, x => x.Kurzname), Ct)).Should().Be(8);
    }

    /// <summary>#660 K11: Der Stempel läuft durch das Netz, ohne es auszulösen.</summary>
    [Fact]
    public async Task Stempel_StehtAmTeam_UndDerTurnierhelferAendertDasTurnierNicht()
    {
        await using (var sitzung = _umgebung.SitzungOeffnen(_turnierleitung))
            await sitzung.ServiceProvider.GetRequiredService<TurnierzuordnungService>()
                .ZuordnenAsync([KONTO], [EIGENES], Benutzergruppe.Turnierhelfer, Ct);

        await using var helfer = _umgebung.SitzungOeffnen(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierhelfer, FREMDES));
        var context = Context(helfer);
        var vorher = await context.TurnierInstanzen.AsNoTracking().SingleAsync(t => t.Id == FREMDES, Ct);
        var spiel = await context.Spiele.OrderByDescending(s => s.Id).FirstAsync(s => s.TurnierInstanzId == FREMDES, Ct);
        spiel.HeimPlatzhalterName = "Sieger";
        await context.SaveChangesAsync(Ct);

        spiel.GeaendertVonNummer.Should().Be(1);
        (await context.TurnierInstanzen.AsNoTracking().SingleAsync(t => t.Id == FREMDES, Ct)).GeaendertAm.Should().Be(vorher.GeaendertAm);
        // Das Turnier der Turnierleitung sieht der Helfer nicht.
        await using var administrator = _umgebung.SitzungOeffnen();
        (await Context(administrator).TurnierInstanzen.SingleAsync(t => t.Id == EIGENES, Ct)).GeaendertVonNummer.Should().Be(1);
    }

    // ── Hilfen ─────────────────────────────────────

    private static TurnierverwaltungDbContext Context(IServiceScope sitzung) =>
        sitzung.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();

    private static Task<Spiel> SpielAsync(TurnierverwaltungDbContext context, int turnier) =>
        context.Spiele.OrderBy(s => s.Id).FirstAsync(s => s.TurnierInstanzId == turnier, Ct);

    private static Task Hinzufuegen(TurnierverwaltungDbContext context, object neu)
    {
        context.Add(neu);
        return Task.CompletedTask;
    }

    private static Turnierzuordnung Zuordnung(int turnier, Benutzergruppe gruppe) =>
        new() { BenutzerkontoId = KONTO, TurnierInstanzId = turnier, Gruppe = gruppe };

    private static TurnierRundeEingabe Runde(string name, Rundenart art, int eingang, int ausgang) => new(name, art, eingang, ausgang, 1);
}
