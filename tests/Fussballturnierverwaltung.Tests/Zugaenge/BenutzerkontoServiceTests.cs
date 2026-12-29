using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.DataProtection;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#847 K1, K6, K7, K9, K11: Verwaltung der Benutzer nur für den App-Administrator, Codes nie im Klartext
/// gespeichert.</summary>
public class BenutzerkontoServiceTests
{
    private readonly ZugangsUmgebung _umgebung = new();

    // ── Rechte (K9) ────────────────────────────────

    public static TheoryData<string> Aufrufe() => [.. _aufrufe.Keys];

    private static readonly Dictionary<string, Func<BenutzerkontoService, int, DateTime, Task>> _aufrufe = new()
    {
        ["Alle abrufen"] = (s, _, _) => s.AlleAbrufenAsync(),
        ["Anlegen"] = (s, _, frist) => s.AnlegenAsync(new("Neu", frist)),
        ["Aktualisieren"] = (s, id, frist) => s.AktualisierenAsync(id, new("Neu", frist)),
        ["Deaktivieren"] = (s, id, _) => s.DeaktiviertSetzenAsync(id, true),
        ["Code erneuern"] = (s, id, _) => s.CodeErneuernAsync(id),
        ["Code abrufen"] = (s, id, _) => s.CodeAbrufenAsync(id),
        ["Löschen"] = (s, id, _) => s.LoeschenAsync(id),
        ["Anonymisieren"] = (s, id, _) => s.AnonymisierenAsync(id),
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
        // Eine neue Methode ohne Fall oben fiele sonst nicht auf.
        typeof(BenutzerkontoService).GetMethods().Where(m => m.DeclaringType == typeof(BenutzerkontoService))
            .Select(m => m.Name).Should().HaveCount(_aufrufe.Count);
    }

    // ── Geheimnisse (K11) ──────────────────────────

    [Fact]
    public async Task Datenbank_EnthaeltKeinenCodeImKlartext()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await using var context = _umgebung.NeuerContext();
        var zugang = await context.Benutzerkonten.FindAsync([id], TestContext.Current.CancellationToken);

        var gespeichert = $"{zugang!.SchluesselGeschuetzt}|{zugang.PinGeschuetzt}|{zugang.Name}";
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
        var zugang = new Benutzerkonto();
        _umgebung.Geheimnisse.NeuVergeben(zugang, []);

        new ZugangsGeheimnisse(new GeheimnisSchutz(new EphemeralDataProtectionProvider())).Oeffnen(zugang).Should().BeNull();
    }

    /// <summary>#847 K4: Mit diesen Zwecken hat #658 die Codes geschützt. Andere machten alle ausgeteilten ungültig.</summary>
    [Fact]
    public void CodesAusDenHelferZugaengen_BleibenLesbar()
    {
        var schutz = new GeheimnisSchutz(new EphemeralDataProtectionProvider());
        var konto = new Benutzerkonto
        {
            SchluesselGeschuetzt = schutz.Schuetzen("TurnierZugang.Schluessel", "schluessel"),
            PinGeschuetzt = schutz.Schuetzen("TurnierZugang.Pin", "12345678")
        };

        (new ZugangsGeheimnisse(schutz).Oeffnen(konto) == new ZugangCode("schluessel", "12345678")).Should().BeTrue();
    }

    // ── Anlegen (K1) ───────────────────────────────

    [Fact]
    public async Task NeuerBenutzer_BrauchtWederTurnierNochFrist_UndHatEinenCode()
    {
        int id = await _umgebung.Verwaltung().AnlegenAsync(new(" Anna "));

        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Should().ContainSingle()
            .Which.Should().Be(new BenutzerAnzeige(id, "Anna", null, false, false, BenutzerZustand.NichtAngemeldet));
        (await _umgebung.Zuordnung().TurniereAbrufenAsync(id)).Should().BeEmpty();
        var code = (await _umgebung.Verwaltung().CodeAbrufenAsync(id))!;
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Fehler.Should().BeNull();
    }

    // ── Löschen und Anonymisieren (K6, K7) ─────────

    /// <summary>K6: Nur die Zuordnung zu einem Turnier sperrt, eine frühere Anmeldung nicht.</summary>
    [Fact]
    public async Task Loeschen_GehtNurOhneTurnierzuordnung()
    {
        var (zugeordnet, _) = await _umgebung.ZugangAnlegenAsync("Anna");
        var (angemeldet, code) = await _umgebung.ZugangAnlegenAsync("Ben");
        await _umgebung.Zuordnung().ZuordnenAsync([zugeordnet], [ZugangsUmgebung.TURNIER], Benutzergruppe.Zuschauer);
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Fehler.Should().BeNull();
        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Select(b => (b.Id, b.IstLoeschbar)).Should()
            .Equal((zugeordnet, false), (angemeldet, true));

        await _umgebung.Verwaltung().LoeschenAsync(angemeldet);
        await FluentActions.Awaiting(() => _umgebung.Verwaltung().LoeschenAsync(zugeordnet)).Should()
            .ThrowAsync<InvalidOperationException>().WithMessage("*noch einem Turnier zugeordnet*");

        await _umgebung.Zuordnung().EntfernenAsync(zugeordnet, ZugangsUmgebung.TURNIER, Benutzergruppe.Zuschauer);
        await _umgebung.Verwaltung().LoeschenAsync(zugeordnet);

        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Anonymisiert_BleibtNurDieId_UndNichtsBringtIhnZurueck()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync("Anna", appAdministrator: true);
        await _umgebung.Zuordnung().ZuordnenAsync([id], [ZugangsUmgebung.TURNIER], Benutzergruppe.Turnierleitung);
        var verwaltung = _umgebung.Verwaltung();

        await verwaltung.AnonymisierenAsync(id);

        (await verwaltung.AlleAbrufenAsync()).Should().ContainSingle()
            .Which.Should().Be(new BenutzerAnzeige(id, "", _umgebung.Morgen, false, false, BenutzerZustand.Anonymisiert));
        (await _umgebung.Zuordnung().TeamAbrufenAsync(ZugangsUmgebung.TURNIER)).Should().BeEmpty();
        (await verwaltung.CodeAbrufenAsync(id) is null).Should().BeTrue();
        foreach (var versuch in new Func<Task>[]
            { () => verwaltung.DeaktiviertSetzenAsync(id, false), () => verwaltung.CodeErneuernAsync(id), () => verwaltung.AktualisierenAsync(id, new("Anna")) })
            await versuch.Should().ThrowAsync<InvalidOperationException>().WithMessage("*anonymisiert*");
    }

    // ── Eingaben ───────────────────────────────────

    [Fact]
    public async Task Eingabe_BrauchtNamenUndKuenftigeFrist()
    {
        var verwaltung = _umgebung.Verwaltung();
        var jetzt = _umgebung.Zeit.Jetzt.UtcDateTime;

        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(new(" ", _umgebung.Morgen))).Should().ThrowAsync<ValidationException>();
        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(new(new string('x', 101), _umgebung.Morgen))).Should().ThrowAsync<ValidationException>();
        await FluentActions.Awaiting(() => verwaltung.AnlegenAsync(new("Anna", jetzt))).Should().ThrowAsync<ValidationException>();
        (await verwaltung.AlleAbrufenAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task AbgelaufenerBenutzer_LaesstSichUmbenennenAberNichtZurueckdatieren()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        var frist = _umgebung.Morgen;
        _umgebung.Zeit.Weiter(TimeSpan.FromDays(2));

        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Ben", frist));
        await FluentActions.Awaiting(() => _umgebung.Verwaltung().AktualisierenAsync(id, new("Cem", frist.AddHours(1))))
            .Should().ThrowAsync<ValidationException>();

        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Should().ContainSingle()
            .Which.Should().Be(new BenutzerAnzeige(id, "Ben", frist, false, false, BenutzerZustand.Abgelaufen));
    }

    /// <summary>Ein neuer Code gilt mindestens 24 Stunden; eine spätere Frist wird nicht verkürzt.</summary>
    [Theory]
    [InlineData(-48, 24)]
    [InlineData(1, 24)]
    [InlineData(72, 72)]
    public async Task NeuerCode_VerlaengertEineKurzeFrist(int fristInStunden, int erwartetInStunden)
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        var jetzt = _umgebung.Zeit.Jetzt.UtcDateTime;
        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Anna", jetzt.AddHours(Math.Abs(fristInStunden))));
        // Eine abgelaufene Frist entsteht nur durch Warten
        if (fristInStunden < 0) _umgebung.Zeit.Weiter(TimeSpan.FromHours(-2 * fristInStunden));

        await _umgebung.Verwaltung().CodeErneuernAsync(id);

        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Single().GueltigBis.Should()
            .Be(_umgebung.Zeit.Jetzt.UtcDateTime.AddHours(erwartetInStunden));
        var pin = (await _umgebung.Verwaltung().CodeAbrufenAsync(id))!.Pin;
        (await _umgebung.Anmeldung().MitPinAsync(pin, null)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task NeuerCode_LaesstUnbefristetUnbefristet()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Anna"));

        await _umgebung.Verwaltung().CodeErneuernAsync(id);

        (await _umgebung.Verwaltung().AlleAbrufenAsync()).Single().GueltigBis.Should().BeNull();
    }

    [Fact]
    public async Task GeloeschterBenutzer_WirdBeimAendernGemeldet()
    {
        var (id, _) = await _umgebung.ZugangAnlegenAsync();
        var offeneSeite = _umgebung.Verwaltung();
        await offeneSeite.DeaktiviertSetzenAsync(id, false);
        await _umgebung.Verwaltung().LoeschenAsync(id);

        await FluentActions.Awaiting(() => offeneSeite.DeaktiviertSetzenAsync(id, true)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => offeneSeite.LoeschenAsync(id)).Should().NotThrowAsync("er ist ja weg");
    }

    // ── Anzeige ────────────────────────────────────

    [Fact]
    public async Task Zustand_FolgtDerAnmeldungAufDerOffenenSeite()
    {
        var offeneSeite = _umgebung.Verwaltung();
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        async Task<BenutzerZustand> ZustandAsync() => (await offeneSeite.AlleAbrufenAsync()).Single().Zustand;

        (await ZustandAsync()).Should().Be(BenutzerZustand.NichtAngemeldet);
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null);
        (await ZustandAsync()).Should().Be(BenutzerZustand.Angemeldet);
        await offeneSeite.DeaktiviertSetzenAsync(id, true);
        (await ZustandAsync()).Should().Be(BenutzerZustand.Deaktiviert);
    }
}
