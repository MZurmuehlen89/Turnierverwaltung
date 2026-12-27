using System.Globalization;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.DataProtection;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#658 K9, K11: Verwaltung der Zugänge nur für den Administrator, Codes nie im Klartext gespeichert.</summary>
public class TurnierZugangServiceTests
{
    private readonly ZugangsUmgebung _umgebung = new();

    // ── Rechte (K9) ────────────────────────────────

    public static TheoryData<string> Aufrufe() => [.. _aufrufe.Keys];

    private static readonly Dictionary<string, Func<TurnierZugangService, int, DateTime, Task>> _aufrufe = new()
    {
        ["Alle abrufen"] = (s, _, _) => s.AlleAbrufenAsync(ZugangsUmgebung.TURNIER),
        ["Anlegen"] = (s, _, frist) => s.AnlegenAsync(ZugangsUmgebung.TURNIER, new("Neu", frist)),
        ["Aktualisieren"] = (s, id, frist) => s.AktualisierenAsync(id, new("Neu", frist)),
        ["Sperren"] = (s, id, _) => s.SperreSetzenAsync(id, true),
        ["Code erneuern"] = (s, id, _) => s.CodeErneuernAsync(id),
        ["Code abrufen"] = (s, id, _) => s.CodeAbrufenAsync(id),
        ["Löschen"] = (s, id, _) => s.LoeschenAsync(id),
    };

    [Theory]
    [MemberData(nameof(Aufrufe))]
    public async Task NurDerAdministrator_ErreichtDenDienst(string name)
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        Task AufrufenAls(IAktuellerBenutzer benutzer) => _aufrufe[name](_umgebung.Verwaltung(benutzer), id, _umgebung.Morgen);

        await FluentActions.Awaiting(() => AufrufenAls(ZugangsUmgebung.Als(Benutzer.Helfer(id, "Anna")))).Should().ThrowAsync<KeinZugriffException>();
        await FluentActions.Awaiting(() => AufrufenAls(new SitzungsBenutzer())).Should().ThrowAsync<NichtAngemeldetException>();
        await FluentActions.Awaiting(() => AufrufenAls(new HostBenutzer())).Should().NotThrowAsync();
    }

    [Fact]
    public void AufrufListe_NenntJedeOeffentlicheMethode()
    {
        // Eine neue Methode ohne Fall oben fiele sonst nicht auf. Fristvorschlag rechnet nur mit der Uhr.
        typeof(TurnierZugangService).GetMethods().Where(m => m.DeclaringType == typeof(TurnierZugangService))
            .Select(m => m.Name).Except([nameof(TurnierZugangService.Fristvorschlag)]).Should().HaveCount(_aufrufe.Count);
    }

    // ── Geheimnisse (K11) ──────────────────────────

    [Fact]
    public async Task Datenbank_EnthaeltKeinenCodeImKlartext()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await using var context = _umgebung.NeuerContext();
        var zugang = await context.TurnierZugaenge.FindAsync([id], TestContext.Current.CancellationToken);

        var gespeichert = $"{zugang!.SchluesselGeschuetzt}|{zugang.PinGeschuetzt}|{zugang.Bezeichnung}";
        gespeichert.Contains(code.Pin).Should().BeFalse();
        gespeichert.Contains(code.Schluessel).Should().BeFalse();
        code.ToString().Contains(code.Pin).Should().BeFalse("ein Code kann in eine Meldung geraten");
    }

    [Fact]
    public async Task Codes_SindLangGenugUndVerschieden()
    {
        var (_, erster) = await _umgebung.ZugangAnlegenAsync();
        var (_, zweiter) = await _umgebung.ZugangAnlegenAsync();

        (erster.Pin.Length == 8 && erster.Pin.All(char.IsAsciiDigit)).Should().BeTrue();
        (erster.Schluessel.Length >= 43 && erster.Schluessel.All(z => char.IsAsciiLetterOrDigit(z) || z is '-' or '_')).Should().BeTrue();
        (erster.Pin != zweiter.Pin && erster.Schluessel != zweiter.Schluessel).Should().BeTrue();
    }

    [Fact]
    public void AndererSchluesselring_MachtDenCodeUnlesbar_OhneFehler()
    {
        var zugang = new TurnierZugang();
        _umgebung.Geheimnisse.NeuVergeben(zugang, []);

        new ZugangsGeheimnisse(new GeheimnisSchutz(new EphemeralDataProtectionProvider())).Oeffnen(zugang).Should().BeNull();
    }

    // ── Eingaben ───────────────────────────────────

    [Fact]
    public async Task Eingabe_BrauchtBezeichnungUndKuenftigeFrist()
    {
        var verwaltung = _umgebung.Verwaltung();
        var jetzt = _umgebung.Zeit.Jetzt.UtcDateTime;

        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(1, new(" ", _umgebung.Morgen))).Should().ThrowAsync<ValidationException>();
        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(1, new(new string('x', 101), _umgebung.Morgen))).Should().ThrowAsync<ValidationException>();
        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(1, new("Anna", jetzt))).Should().ThrowAsync<ValidationException>();
        (await verwaltung.AlleAbrufenAsync(1)).Should().BeEmpty();
    }

    [Fact]
    public async Task AbgelaufenerZugang_LaesstSichUmbenennenAberNichtZurueckdatieren()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        var frist = _umgebung.Morgen;
        _umgebung.Zeit.Weiter(TimeSpan.FromDays(2));

        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Ben", frist));
        await FluentActions.Awaiting(() => _umgebung.Verwaltung().AktualisierenAsync(id, new("Cem", frist.AddHours(1))))
            .Should().ThrowAsync<ValidationException>();

        (await _umgebung.Verwaltung().AlleAbrufenAsync(1)).Should().ContainSingle()
            .Which.Should().Be(new ZugangAnzeige(id, "Ben", frist, ZugangsZustand.Abgelaufen));
    }

    [Fact]
    public async Task GeloeschterZugang_WirdBeimAendernGemeldet()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        var offeneSeite = _umgebung.Verwaltung();
        await offeneSeite.SperreSetzenAsync(id, false);
        await _umgebung.Verwaltung().LoeschenAsync(id);

        await FluentActions.Awaiting(() => offeneSeite.SperreSetzenAsync(id, true)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => offeneSeite.LoeschenAsync(id)).Should().NotThrowAsync("er ist ja weg");
    }

    // ── Anzeige und Frist ──────────────────────────

    [Fact]
    public async Task Zustand_FolgtDerAnmeldungAufDerOffenenSeite()
    {
        var offeneSeite = _umgebung.Verwaltung();
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        async Task<ZugangsZustand> ZustandAsync() => (await offeneSeite.AlleAbrufenAsync(1)).Single().Zustand;

        (await ZustandAsync()).Should().Be(ZugangsZustand.Frei);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null);
        (await ZustandAsync()).Should().Be(ZugangsZustand.Angemeldet);
        await offeneSeite.SperreSetzenAsync(id, true);
        (await ZustandAsync()).Should().Be(ZugangsZustand.Gesperrt);
    }

    [Theory]
    [InlineData(null, 12)]
    [InlineData("2027-06-10", 12)]
    [InlineData("2027-06-12", 12)]
    [InlineData("2027-06-14", 14)]
    public void Fristvorschlag_IstDasEndeDesLetztenTurniertags(string? enddatum, int tag)
    {
        var frist = _umgebung.Verwaltung().Fristvorschlag(enddatum is null ? null : DateOnly.Parse(enddatum, CultureInfo.InvariantCulture));

        frist.Kind.Should().Be(DateTimeKind.Utc);
        frist.ToLocalTime().Should().Be(new DateTime(2027, 6, tag, 23, 59, 0, DateTimeKind.Local));
    }
}
