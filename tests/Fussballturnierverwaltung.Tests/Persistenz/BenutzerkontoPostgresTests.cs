using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#847 K2, K6–K8, K13 und #658 K6 gegen PostgreSQL: Kaskaden, Eindeutigkeit, gleichzeitige Anmeldung, feste
/// IDs.</summary>
public sealed class BenutzerkontoPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ZugangsUmgebung Umgebung()
    {
        datenbank.VerfuegbarOderUeberspringen();
        return new ZugangsUmgebung(datenbank.NeuerContext);
    }

    private async Task<int> TurnierAsync()
    {
        await using var context = datenbank.NeuerContext();
        var turnier = new TurnierInstanz { Name = "Zugangsprobe", SaisonOderJahr = "2027" };
        context.Add(turnier);
        await context.SaveChangesAsync(Ct);
        return turnier.Id;
    }

    // ── Turnierzuordnung ───────────────────────────

    [Fact]
    public async Task ZweiTurniere_VerschiedeneGruppen_UndDieZweiteGruppeErsetztDieErste()
    {
        var umgebung = Umgebung();
        int a = await TurnierAsync(), b = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        var seite = umgebung.Zuordnung();

        await seite.ZuordnenAsync([id], [a], Benutzergruppe.Turnierleitung, Ct);
        await seite.ZuordnenAsync([id], [b], Benutzergruppe.Turnierhelfer, Ct);
        // Eine zweite Oberfläche ändert, danach dieselbe Seite zurück auf den Wert, den ihr Kontext noch kennt
        await umgebung.Zuordnung().ZuordnenAsync([id], [a], Benutzergruppe.Zuschauer, Ct, Benutzergruppe.Turnierleitung);
        await seite.ZuordnenAsync([id], [a], Benutzergruppe.Turnierleitung, Ct, Benutzergruppe.Zuschauer);

        (await umgebung.Zuordnung().TurniereAbrufenAsync(id, Ct)).Select(t => (t.TurnierId, t.Gruppe)).Should()
            .BeEquivalentTo([(a, Benutzergruppe.Turnierleitung), (b, Benutzergruppe.Turnierhelfer)]);
    }

    [Fact]
    public async Task Mehrfachzuordnung_MitEinemGeloeschtenTurnier_OrdnetKeinenZu()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (anna, _) = await umgebung.ZugangAnlegenAsync("Anna");
        var (ben, _) = await umgebung.ZugangAnlegenAsync("Ben");
        var seite = umgebung.Zuordnung();

        await seite.Invoking(s => s.ZuordnenAsync([anna, ben], [turnier, int.MaxValue], Benutzergruppe.Zuschauer, Ct))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("Die Zuordnung*");
        (await umgebung.Zuordnung().TeamAbrufenAsync(turnier, Ct)).Should().BeEmpty();

        // Der Kontext der offenen Seite schleppt nichts mit
        await seite.ZuordnenAsync([anna], [turnier], Benutzergruppe.Zuschauer, Ct);
        (await umgebung.Zuordnung().TeamAbrufenAsync(turnier, Ct)).Should().ContainSingle();
    }

    /// <summary>#859 K7: Setzen und Entfernen in einem Paket gelten zusammen oder gar nicht.</summary>
    [Fact]
    public async Task Aenderungspaket_MitEinemGeloeschtenTurnier_LaesstAllesStehen()
    {
        var umgebung = Umgebung();
        int a = await TurnierAsync(), b = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        var seite = umgebung.Zuordnung();
        await seite.ZuordnenAsync([id], [a], Benutzergruppe.Zuschauer, Ct);

        await seite.Invoking(s => s.AendernAsync(
                [new(id, a, null, Benutzergruppe.Zuschauer), new(id, b, Benutzergruppe.Turnierhelfer, null),
                    new(id, int.MaxValue, Benutzergruppe.Zuschauer, null)], Ct))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("Die Zuordnung*");

        (await umgebung.Zuordnung().TurniereAbrufenAsync(id, Ct)).Select(t => (t.TurnierId, t.Gruppe)).Should()
            .Equal((a, Benutzergruppe.Zuschauer));
    }

    /// <summary>Eine zweite Oberfläche ordnet zwischen Lesen und Speichern zu: Der zweite Anlauf sieht deren Zuordnung und
    /// überschreibt sie nicht (#866 K3a).</summary>
    [Fact]
    public async Task GleichzeitigZugeordnet_BehaeltDenFremdenStand()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();

        await SpeichernMitDazwischenAsync(umgebung,
            () => umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Zuschauer, Ct),
            new(id, turnier, Benutzergruppe.Turnierhelfer, null));

        await TeamSollSeinAsync(umgebung, turnier, Benutzergruppe.Zuschauer);
    }

    /// <summary>Ändert ein anderer die Rolle zwischen Lesen und Schreiben, fällt das am Concurrency-Token auf.</summary>
    [Theory]
    [InlineData(Benutzergruppe.Turnierhelfer)]
    [InlineData(null)]
    public async Task GleichzeitigGeaendert_BehaeltDenFremdenStand(Benutzergruppe? gewuenscht)
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        await umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Zuschauer, Ct);

        await SpeichernMitDazwischenAsync(umgebung,
            () => umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Turnierleitung, Ct, Benutzergruppe.Zuschauer),
            new(id, turnier, gewuenscht, Benutzergruppe.Zuschauer));

        await TeamSollSeinAsync(umgebung, turnier, Benutzergruppe.Turnierleitung);
    }

    [Fact]
    public async Task InzwischenGeaendert_WeistDasGanzePaketAb()
    {
        var umgebung = Umgebung();
        int a = await TurnierAsync(), b = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        var seite = umgebung.Zuordnung();
        await seite.ZuordnenAsync([id], [a], Benutzergruppe.Zuschauer, Ct);
        await umgebung.Zuordnung().ZuordnenAsync([id], [a], Benutzergruppe.Turnierleitung, Ct, Benutzergruppe.Zuschauer);

        await seite.Invoking(s => s.AendernAsync(
                [new(id, b, Benutzergruppe.Turnierhelfer, null), new(id, a, null, Benutzergruppe.Zuschauer)], Ct))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*an anderer Stelle geändert*Abbrechen*");

        (await umgebung.Zuordnung().TurniereAbrufenAsync(id, Ct)).Select(t => (t.TurnierId, t.Gruppe)).Should()
            .Equal((a, Benutzergruppe.Turnierleitung));
    }

    /// <summary>#866 K3b: Hat ein anderer schon dasselbe getan, gelingt das Speichern.</summary>
    [Fact]
    public async Task SchonWieGewuenscht_IstKeinFehler()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        var seite = umgebung.Zuordnung();
        await seite.ZuordnenAsync([id], [turnier], Benutzergruppe.Zuschauer, Ct);
        await umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Turnierhelfer, Ct, Benutzergruppe.Zuschauer);

        await seite.ZuordnenAsync([id], [turnier], Benutzergruppe.Turnierhelfer, Ct, Benutzergruppe.Zuschauer);

        await TeamSollSeinAsync(umgebung, turnier, Benutzergruppe.Turnierhelfer);
    }

    private async Task SpeichernMitDazwischenAsync(ZugangsUmgebung umgebung, Func<Task> anderer, Zuordnungsaenderung eigene)
    {
        await using var context = new TurnierverwaltungDbContext(new DbContextOptionsBuilder<TurnierverwaltungDbContext>()
            .UseNpgsql(datenbank.Verbindung).AddInterceptors(new Dazwischen(anderer)).Options);
        await FluentActions.Awaiting(() => new TurnierzuordnungRepository(context).AendernAsync([eigene], Ct))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*an anderer Stelle geändert*");
    }

    private static async Task TeamSollSeinAsync(ZugangsUmgebung umgebung, int turnier, Benutzergruppe gruppe) =>
        (await umgebung.Zuordnung().TeamAbrufenAsync(turnier, Ct)).Should().ContainSingle().Which.Gruppe.Should().Be(gruppe);

    /// <summary>Führt vor dem ersten Speichern einmal etwas anderes aus.</summary>
    private sealed class Dazwischen(Func<Task> vorgang) : SaveChangesInterceptor
    {
        private bool _erledigt;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_erledigt) return result;
            _erledigt = true;
            await vorgang();
            return result;
        }
    }

    [Fact]
    public async Task TurnierGeloescht_NimmtSeinTeamMit_DieBenutzerBleiben()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync(), anderes = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        await umgebung.Zuordnung().ZuordnenAsync([id], [turnier, anderes], Benutzergruppe.Turnierleitung, Ct);

        await using var context = datenbank.NeuerContext();
        await new TurnierInstanzRepository(context).LoeschenMitSpielen(turnier, Ct);

        (await umgebung.Zuordnung().TurniereAbrufenAsync(id, Ct)).Select(t => t.TurnierId).Should().Equal(anderes);
        (await context.Benutzerkonten.AnyAsync(k => k.Id == id, Ct)).Should().BeTrue();
    }

    [Fact]
    public async Task Klon_BekommtKeinTeam()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        await umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Turnierleitung, Ct);
        await using var context = datenbank.NeuerContext();

        var klon = await new TurnierKlonService(new TurnierInstanzRepository(context), new HostBenutzer(), NullLogger<TurnierKlonService>.Instance)
            .KlonenAsync(turnier, "Klon", "2028", TurnierStatus.Geplant, Ct);

        (await context.Turnierzuordnungen.AnyAsync(z => z.TurnierInstanzId == klon.Id, Ct)).Should().BeFalse();
    }

    // ── Löschen und Anonymisieren ──────────────────

    [Fact]
    public async Task Loeschen_ErstOhneZuordnung_DieIdWirdNichtWiederverwendet()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (alt, _) = await umgebung.ZugangAnlegenAsync();
        await umgebung.Zuordnung().ZuordnenAsync([alt], [turnier], Benutzergruppe.Zuschauer, Ct);
        await FluentActions.Awaiting(() => umgebung.Verwaltung().LoeschenAsync(alt, Ct)).Should()
            .ThrowAsync<InvalidOperationException>().WithMessage("*noch einem Turnier zugeordnet*");
        await umgebung.Zuordnung().EntfernenAsync(alt, turnier, Benutzergruppe.Zuschauer, Ct);

        await umgebung.Verwaltung().LoeschenAsync(alt, Ct);

        (await umgebung.Zuordnung().TeamAbrufenAsync(turnier, Ct)).Should().BeEmpty();
        (await umgebung.ZugangAnlegenAsync()).Id.Should().BeGreaterThan(alt);
    }

    /// <summary>Die Seite hat die Zuordnung selbst gespeichert, ein anderes Gerät entfernt sie: Sie darf dem Löschen nicht
    /// im Weg stehen.</summary>
    [Fact]
    public async Task Loeschen_NachAnderswoEntfernterZuordnung_Gelingt()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        await using var seite = datenbank.NeuerContext();
        await new TurnierzuordnungRepository(seite).AendernAsync([new(id, turnier, Benutzergruppe.Zuschauer, null)], Ct);
        await umgebung.Zuordnung().EntfernenAsync(id, turnier, Benutzergruppe.Zuschauer, Ct);

        await new BenutzerkontoRepository(seite).LoeschenAsync(id, _ => { }, Ct);

        await using var context = datenbank.NeuerContext();
        (await context.Benutzerkonten.AnyAsync(k => k.Id == id, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task Anonymisiert_IstNurNochDieIdUebrig()
    {
        var umgebung = Umgebung();
        int turnier = await TurnierAsync();
        var (id, code) = await umgebung.ZugangAnlegenAsync("Anna Beispiel", appAdministrator: true);
        await umgebung.Zuordnung().ZuordnenAsync([id], [turnier], Benutzergruppe.Turnierleitung, Ct);
        await umgebung.Anmeldung().MitPinAsync(code.Pin, null, Ct);

        await umgebung.Verwaltung().AnonymisierenAsync(id, Ct);

        await using var context = datenbank.NeuerContext();
        var konto = await context.Benutzerkonten.SingleAsync(k => k.Id == id, Ct);
        konto.Name.Should().BeEmpty();
        (konto.SchluesselGeschuetzt is null && konto.PinGeschuetzt is null && konto.GeraeteKennung is null).Should().BeTrue();
        (konto.Deaktiviert, konto.Anonymisiert, konto.IstAppAdministrator).Should().Be((true, true, false));
        (await context.Turnierzuordnungen.AnyAsync(z => z.BenutzerkontoId == id, Ct)).Should().BeFalse();
    }

    // ── Gleichzeitig ───────────────────────────────

    [Fact]
    public async Task VieleGeraeteScannenZugleich_GenauEinesGewinnt()
    {
        var umgebung = Umgebung();
        var (_, code) = await umgebung.ZugangAnlegenAsync();

        var ergebnisse = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => Task.Run(() => umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, Ct), Ct)));

        ergebnisse.Count(e => e.Geraet is not null).Should().Be(1);
        ergebnisse.Where(e => e.Geraet is null).Should().OnlyContain(e => e.Fehler == ZugangsFehler.AnderesGeraet);
    }

    /// <summary>Der Administrator ersetzt den Code zwischen Prüfen und Speichern der Anmeldung: Der zweite Anlauf sieht den
    /// neuen Stand und weist den alten Code ab.</summary>
    [Fact]
    public async Task CodeErneuertWaehrendDerAnmeldung_DerAlteGewinntNicht()
    {
        var umgebung = Umgebung();
        var (id, _) = await umgebung.ZugangAnlegenAsync();
        await using var context = datenbank.NeuerContext();
        var staende = new List<string>();

        await new BenutzerkontoRepository(context).AendernAsync(id, konto =>
        {
            staende.Add(konto.SchluesselGeschuetzt!);
            if (staende.Count == 1) Task.Run(() => umgebung.Verwaltung().CodeErneuernAsync(id, Ct), Ct).Wait(Ct);
            konto.GeraeteKennung = "geraet";
            return true;
        }, Ct);

        (staende.Count == 2 && staende[0] != staende[1]).Should().BeTrue();
    }
}
