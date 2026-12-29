using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>Anmeldeprotokoll (#846).</summary>
public class AnmeldeProtokollTests
{
    private const string ADRESSE = "192.168.1.20";

    private readonly ZugangsUmgebung _umgebung = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── K1: Anmeldungen ────────────────────────────

    [Fact]
    public async Task Anmeldung_MitPin_StehtMitAllenAngabenImProtokoll()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna");

        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct)).Geraet!;

        var eintrag = (await _umgebung.EintraegeAsync()).Should().ContainSingle().Subject;
        eintrag.Should().BeEquivalentTo(new
        {
            ZeitUtc = _umgebung.Zeit.Jetzt.UtcDateTime,
            Ereignis = AnmeldeEreignis.Angemeldet,
            Weg = (AnmeldeWeg?)AnmeldeWeg.Pin,
            BenutzerNummer = (int?)id,
            Name = "Anna",
            Netzadresse = ADRESSE,
            Geraet = geraet.Geraet[..Anmeldeeintrag.GERAET_ZEICHEN],
            NeuesGeraet = true,
            Grund = ""
        });
    }

    [Fact]
    public async Task ErneuteAnmeldung_AufDemselbenGeraet_BindetNichtNeu()
    {
        var (_, code) = await _umgebung.ZugangAnlegenAsync();
        var geraet = (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, ADRESSE, Ct)).Geraet!;

        await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, geraet.Geraet, ADRESSE, Ct);

        var eintraege = await _umgebung.EintraegeAsync();
        eintraege.Select(e => (e.Weg, e.NeuesGeraet)).Should()
            .Equal((AnmeldeWeg.QrCode, true), (AnmeldeWeg.QrCode, false));
    }

    // ── K2: Ablehnungen und Sperre ─────────────────

    [Fact]
    public async Task Ablehnungen_StehenMitGrundImProtokoll()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna");
        await _umgebung.Anmeldung().MitPinAsync("00000000", null, ADRESSE, Ct);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, "fremdes-geraet", ADRESSE, Ct);
        _umgebung.Zeit.Weiter(TimeSpan.FromDays(2));
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct);
        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(id, true, Ct);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct);

        var abgelehnt = (await _umgebung.EintraegeAsync()).Where(e => e.Ereignis == AnmeldeEreignis.Abgelehnt).ToList();

        abgelehnt.Select(e => (e.BenutzerNummer, e.Name, e.Grund)).Should().Equal(
            (null, "", "Code unbekannt"),
            (id, "Anna", "Schon auf einem anderen Gerät angemeldet"),
            (id, "Anna", "Zugang abgelaufen"),
            (id, "Anna", "Zugang deaktiviert"));
    }

    [Fact]
    public async Task VieleFehlversuche_LassenDasProtokollNichtBeliebigWachsen()
    {
        for (int versuch = 0; versuch < Protokollbremse.MAX_JE_QUELLE + 5; versuch++)
            await _umgebung.Anmeldung().MitPinAsync("00000000", null, ADRESSE, Ct);
        for (int quelle = 0; quelle < Protokollbremse.MAX_GESAMT + 5; quelle++)
            await _umgebung.Anmeldung().MitPinAsync("00000000", null, $"quelle-{quelle}", Ct);

        (await _umgebung.EintraegeAsync()).Should().HaveCount(Protokollbremse.MAX_GESAMT);

        _umgebung.Zeit.Weiter(Fehlversuchssperre.ZEITRAUM);
        await _umgebung.Anmeldung().MitPinAsync("00000000", null, ADRESSE, Ct);
        (await _umgebung.EintraegeAsync()).Should().HaveCount(Protokollbremse.MAX_GESAMT + 1);
    }

    [Fact]
    public async Task SinnloseQrAnfragen_VerdraengenWederPinFehlerNochSperre()
    {
        for (int quelle = 0; quelle < Protokollbremse.MAX_GESAMT + 5; quelle++)
            await _umgebung.Anmeldung().MitSchluesselAsync("unsinn", null, $"quelle-{quelle}", Ct);

        await _umgebung.Anmeldung().MitPinAsync("00000000", null, ADRESSE, Ct);
        await _umgebung.Protokoll().GesperrtAsync(ADRESSE, Ct);

        (await _umgebung.EintraegeAsync()).Skip(Protokollbremse.MAX_GESAMT).Select(e => (e.Weg, e.Ereignis)).Should()
            .Equal((AnmeldeWeg.Pin, AnmeldeEreignis.Abgelehnt), (AnmeldeWeg.Pin, AnmeldeEreignis.Gesperrt));
    }

    [Fact]
    public async Task SinnloseQrAnfragen_VerdraengenKeineAblehnungEinesEchtenBenutzers()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, ADRESSE, Ct);
        for (int i = 0; i < Protokollbremse.MAX_JE_QUELLE; i++)
            await _umgebung.Anmeldung().MitSchluesselAsync("falsch", null, ADRESSE, Ct);

        await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, ADRESSE, Ct);

        (await _umgebung.EintraegeAsync()).Should()
            .ContainSingle(e => e.Ereignis == AnmeldeEreignis.Abgelehnt && e.BenutzerNummer == id);
    }

    [Fact]
    public async Task Anmeldung_GiltAuchWennDasProtokollNichtSchreibt()
    {
        var (_, code) = await _umgebung.ZugangAnlegenAsync();
        var protokoll = new AnmeldeProtokoll(new KaputtesProtokoll(), new Protokollbremse(_umgebung.Zeit), _umgebung.Zeit,
            NullLogger<AnmeldeProtokoll>.Instance);
        var context = _umgebung.NeuerContext();
        var anmeldung = new ZugangsAnmeldung(new BenutzerkontoRepository(context), new TurnierzuordnungRepository(context),
            _umgebung.Geheimnisse, protokoll, _umgebung.Zeit);

        var ergebnis = await anmeldung.MitPinAsync(code.Pin, null, ADRESSE, Ct);

        ergebnis.Geraet.Should().NotBeNull();
    }

    private sealed class KaputtesProtokoll : IAnmeldeprotokollRepository
    {
        public Task HinzufuegenAsync(Anmeldeeintrag eintrag, CancellationToken ct = default)
            => Task.FromException(new InvalidOperationException("Datenbank weg"));

        public Task<IReadOnlyList<Anmeldeeintrag>> NeuesteAsync(int? vorId, int anzahl, CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<Anmeldeeintrag>>([]);

        public Task AelterLoeschenAsync(DateTime grenzeUtc, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public async Task Sperre_StehtJeZeitraumEinmalImProtokoll()
    {
        var protokoll = _umgebung.Protokoll();

        await protokoll.GesperrtAsync(ADRESSE, Ct);
        await protokoll.GesperrtAsync(ADRESSE, Ct);

        var eintrag = (await _umgebung.EintraegeAsync()).Should().ContainSingle().Subject;
        eintrag.Ereignis.Should().Be(AnmeldeEreignis.Gesperrt);
        eintrag.Netzadresse.Should().Be(ADRESSE);
    }

    // ── K3: Abmelden und Sperren ───────────────────

    [Fact]
    public async Task AbmeldenUndSperren_StehenImProtokoll()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna");
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct)).Geraet!;
        await _umgebung.Anmeldung().AbmeldenAsync(id, geraet.Geraet, ADRESSE, Ct);
        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(id, true, Ct);
        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(id, false, Ct);
        await _umgebung.Verwaltung().CodeErneuernAsync(id, Ct);
        await _umgebung.Verwaltung().AnonymisierenAsync(id, Ct);

        (await _umgebung.EintraegeAsync()).Select(e => e.Ereignis).Should().Equal(
            AnmeldeEreignis.Angemeldet, AnmeldeEreignis.Abgemeldet, AnmeldeEreignis.Deaktiviert,
            AnmeldeEreignis.NeuerCode, AnmeldeEreignis.Anonymisiert);
    }

    [Fact]
    public async Task AbmeldenEinesFremdenGeraets_WirdNichtProtokolliert()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();

        await _umgebung.Anmeldung().AbmeldenAsync(id, "fremdes-geraet", ADRESSE, Ct);

        (await _umgebung.EintraegeAsync()).Should().BeEmpty();
    }

    // ── K4: Keine Geheimnisse ──────────────────────

    [Fact]
    public async Task KeinEintrag_EnthaeltPinOderSchluessel()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, "fremdes-geraet", ADRESSE, Ct);
        await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel + "x", null, ADRESSE, Ct);
        await _umgebung.Verwaltung().CodeErneuernAsync(id, Ct);
        await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null, ADRESSE, Ct);

        var texte = (await _umgebung.EintraegeAsync())
            .SelectMany(e => new[] { e.Name, e.Netzadresse, e.Geraet, e.Grund }).ToList();

        // Ohne die Werte in der Meldung: Auch Testmeldungen nennen keinen Code
        texte.Exists(t => t.Contains(code.Pin, StringComparison.Ordinal) || t.Contains(code.Schluessel, StringComparison.Ordinal))
            .Should().BeFalse();
    }

    // ── K5: Löschen und Anonymisieren ──────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NachAnonymisierenOderLoeschen_BleibenDieEintraegeOhnePersonenbezug(bool loeschen)
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna");
        var (andere, andererCode) = await _umgebung.ZugangAnlegenAsync("Ben");
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null, ADRESSE, Ct);
        await _umgebung.Anmeldung().MitPinAsync(andererCode.Pin, null, ADRESSE, Ct);

        if (loeschen) await _umgebung.Verwaltung().LoeschenAsync(id, Ct);
        else await _umgebung.Verwaltung().AnonymisierenAsync(id, Ct);

        var eintraege = await _umgebung.EintraegeAsync();
        eintraege.Where(e => e.BenutzerNummer == id).Should().NotBeEmpty().And.AllSatisfy(e =>
        {
            e.Name.Should().Be($"Anonymisiert #{id}");
            e.Netzadresse.Should().BeEmpty();
            e.Geraet.Should().BeEmpty();
        });
        var fremd = eintraege.Single(e => e.BenutzerNummer == andere);
        (fremd.Name, fremd.Netzadresse).Should().Be(("Ben", ADRESSE));
    }

    // ── K6: Aufbewahrung ───────────────────────────

    [Fact]
    public async Task EintraegeAelterAlsEinJahr_WerdenGeloescht()
    {
        var protokoll = _umgebung.Protokoll();
        await protokoll.ZugangGeaendertAsync(AnmeldeEreignis.Deaktiviert, 1, "alt", Ct);
        _umgebung.Zeit.Weiter(TimeSpan.FromDays(2));
        await protokoll.ZugangGeaendertAsync(AnmeldeEreignis.Deaktiviert, 1, "jung", Ct);
        _umgebung.Zeit.Jetzt = _umgebung.Zeit.Jetzt.AddYears(1).AddDays(-1);

        await _umgebung.Protokoll().AlteLoeschenAsync(Ct);

        (await _umgebung.EintraegeAsync()).Select(e => e.Name).Should().Equal("jung");
    }

    // ── Lesen ──────────────────────────────────────

    [Fact]
    public async Task Seiten_BeginnenBeiDenNeuestenUndSchliessenAneinanderAn()
    {
        await using var context = _umgebung.NeuerContext();
        for (int i = 1; i <= AnmeldeprotokollService.JE_SEITE + 1; i++)
            context.Add(new Anmeldeeintrag { Ereignis = AnmeldeEreignis.Angemeldet, Name = $"{i}" });
        await context.SaveChangesAsync(Ct);
        var service = new AnmeldeprotokollService(new AnmeldeprotokollRepository(_umgebung.NeuerContext()), new HostBenutzer());

        var erste = await service.SeiteAbrufenAsync(ct: Ct);
        var zweite = await service.SeiteAbrufenAsync(erste.Eintraege[^1].Id, Ct);

        erste.Eintraege.Should().HaveCount(AnmeldeprotokollService.JE_SEITE);
        erste.Eintraege[0].Name.Should().Be($"{AnmeldeprotokollService.JE_SEITE + 1}");
        erste.HatMehr.Should().BeTrue();
        zweite.Eintraege.Select(e => e.Name).Should().Equal("1");
        zweite.HatMehr.Should().BeFalse();
    }
}
