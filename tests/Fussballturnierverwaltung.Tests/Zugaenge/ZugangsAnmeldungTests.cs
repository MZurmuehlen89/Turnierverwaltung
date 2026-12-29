using FluentAssertions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Zugaenge;

/// <summary>#658 K5, K6, K13: Anmeldung mit QR-Schlüssel oder PIN und jeder Grund, aus dem ein Code nicht mehr gilt.</summary>
public class ZugangsAnmeldungTests
{
    private readonly ZugangsUmgebung _umgebung = new();

    // ── Anmelden ───────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SchluesselOderPin_MeldetDasGeraetUnterDerBezeichnungAn(bool perSchluessel)
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Feld 1 – Anna");
        await _umgebung.ZugangAnlegenAsync("Feld 2 – Ben");

        var ergebnis = perSchluessel
            ? await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null)
            : await _umgebung.Anmeldung().MitPinAsync(code.Pin, null);

        ergebnis.Fehler.Should().BeNull();
        ergebnis.Geraet!.Benutzer.Should().Be(Benutzer.Helfer(id, "Feld 1 – Anna"));
        (await _umgebung.Anmeldung().PruefenAsync(id, ergebnis.Geraet.Geraet)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task Pin_DarfInGruppenGetipptWerden()
    {
        var (_, code) = await _umgebung.ZugangAnlegenAsync();

        (await _umgebung.Anmeldung().MitPinAsync($" {code.Pin[..4]} {code.Pin[4..]}", null)).Fehler.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1234")]
    public async Task FalscheEingabe_WirdAbgewiesen(string eingabe)
    {
        await _umgebung.ZugangAnlegenAsync();

        (await _umgebung.Anmeldung().MitPinAsync(eingabe, null)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
        (await _umgebung.Anmeldung().MitSchluesselAsync(eingabe, null)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
    }

    [Fact]
    public async Task PinAlsSchluessel_GiltNicht()
    {
        var (_, code) = await _umgebung.ZugangAnlegenAsync();

        // Sonst ließe sich die PIN über den Weg ohne Fehlversuchssperre durchprobieren
        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Pin, null)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
    }

    // ── Ein Gerät je Code ──────────────────────────

    [Fact]
    public async Task ZweitesGeraet_WirdAbgewiesen_DasErsteBleibtAngemeldet()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        var erstes = (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null)).Geraet!;

        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null)).Fehler.Should().Be(ZugangsFehler.AnderesGeraet);
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, "fremdes-geraet")).Fehler.Should().Be(ZugangsFehler.AnderesGeraet);
        (await _umgebung.Anmeldung().PruefenAsync(id, erstes.Geraet)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task DasselbeGeraet_DarfErneutScannen()
    {
        var (_, code) = await _umgebung.ZugangAnlegenAsync();
        var erstes = (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null)).Geraet!;

        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, erstes.Geraet)).Geraet.Should().Be(erstes);
    }

    [Fact]
    public async Task NachDemAbmelden_IstDerCodeFuerEinAnderesGeraetFrei()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        var erstes = (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, null)).Geraet!;

        await _umgebung.Anmeldung().AbmeldenAsync(id, "fremdes-geraet");
        (await _umgebung.Anmeldung().PruefenAsync(id, erstes.Geraet)).Fehler.Should().BeNull("nur das Gerät selbst meldet sich ab");

        await _umgebung.Anmeldung().AbmeldenAsync(id, erstes.Geraet);
        (await _umgebung.Anmeldung().PruefenAsync(id, erstes.Geraet)).Fehler.Should().NotBeNull();
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Fehler.Should().BeNull();
    }

    // ── Gilt nicht mehr ────────────────────────────

    [Fact]
    public async Task Abgelaufen_WederAnmeldungNochOffeneSitzung()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;
        var ende = _umgebung.Morgen;

        _umgebung.Zeit.Jetzt = ende;

        var offen = await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet);
        var neu = await _umgebung.Anmeldung().MitPinAsync(code.Pin, null);
        (offen.Fehler, offen.AbgelaufenUtc).Should().Be((ZugangsFehler.Abgelaufen, ende));
        (neu.Fehler, neu.AbgelaufenUtc).Should().Be((ZugangsFehler.Abgelaufen, ende));
    }

    [Fact]
    public async Task VerlaengertNachAblauf_KannSichDerHelferWiederAnmelden()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await _umgebung.Anmeldung().MitPinAsync(code.Pin, null);
        _umgebung.Zeit.Jetzt = _umgebung.Morgen;

        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Feld 1 – Anna", _umgebung.Morgen));

        // Das Cookie ist mit dem Ablauf weg, das Gerät kommt also wie ein neues
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task Deaktiviert_MeldetAb_UndNachDemAktivierenGiltDerselbeCode()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;

        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(id, true);
        (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Deaktiviert);
        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Deaktiviert);

        await _umgebung.Verwaltung().DeaktiviertSetzenAsync(id, false);
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task NeuerCode_ErsetztDenAltenUndMeldetDasGeraetAb()
    {
        var (id, alt) = await _umgebung.ZugangAnlegenAsync();
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(alt.Pin, null)).Geraet!;

        await _umgebung.Verwaltung().CodeErneuernAsync(id);
        var neu = (await _umgebung.Verwaltung().CodeAbrufenAsync(id))!;

        (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
        (await _umgebung.Anmeldung().MitPinAsync(alt.Pin, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
        (await _umgebung.Anmeldung().MitSchluesselAsync(alt.Schluessel, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
        (await _umgebung.Anmeldung().MitSchluesselAsync(neu.Schluessel, null)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task Anonymisiert_GiltNichtMehr()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;

        await _umgebung.Verwaltung().AnonymisierenAsync(id);

        (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Deaktiviert);
        (await _umgebung.Anmeldung().MitPinAsync(code.Pin, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, geraet.Geraet)).Fehler.Should().Be(ZugangsFehler.Unbekannt);
    }

    [Fact]
    public async Task OhneFrist_LaeuftDieAnmeldungNieAb()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync();
        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Anna"));
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;

        _umgebung.Zeit.Weiter(TimeSpan.FromDays(3650));

        (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Fehler.Should().BeNull();
    }

    // ── App-Administrator (#847) ───────────────────

    [Fact]
    public async Task AppAdministrator_IstAuchMitPinAdministrator_BisIhmDasRechtFehlt()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna", appAdministrator: true);
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;
        geraet.Benutzer.Should().Be(new Benutzer(BenutzerArt.Administrator, "Anna", id));
        geraet.Benutzer.NurLesen.Should().BeFalse();

        await _umgebung.Verwaltung().AktualisierenAsync(id, new("Anna"));

        var jetzt = (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Geraet!.Benutzer;
        jetzt.IstAdministrator.Should().BeFalse();
        jetzt.NurLesen.Should().BeTrue();
    }

    // ── Rechte je Turnier (#659) ───────────────────

    [Fact]
    public async Task Pruefung_LiefertDieGruppenVonJetzt_OhneVorlagen()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Anna");
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;
        await _umgebung.Zuordnung().ZuordnenAsync(
            [id], [ZugangsUmgebung.TURNIER, ZugangsUmgebung.VORLAGE], Benutzergruppe.Turnierleitung);

        async Task<Benutzer> JetztAsync() => (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Geraet!.Benutzer;

        (await JetztAsync()).Turniere.Should().Be(ZugangsUmgebung.Mitglied(Benutzergruppe.Turnierleitung, ZugangsUmgebung.TURNIER).Turniere);
        await _umgebung.Zuordnung().EntfernenAsync(id, ZugangsUmgebung.TURNIER, Benutzergruppe.Turnierleitung);
        (await JetztAsync()).Turniere.Should().Be(Turnierzugang.Keiner);
    }

    // ── Umbenennen (K13) ───────────────────────────

    [Fact]
    public async Task Umbenannt_BleibtAngemeldet_CodeGiltWeiter_NeuerNameKommtAn()
    {
        var (id, code) = await _umgebung.ZugangAnlegenAsync("Feld 1 – Anna");
        var geraet = (await _umgebung.Anmeldung().MitPinAsync(code.Pin, null)).Geraet!;

        await _umgebung.Verwaltung().AktualisierenAsync(id, new(" Feld 1 – Ben ", _umgebung.Morgen));

        (await _umgebung.Anmeldung().PruefenAsync(id, geraet.Geraet)).Geraet!.Benutzer.Should().Be(Benutzer.Helfer(id, "Feld 1 – Ben"));
        (await _umgebung.Anmeldung().MitSchluesselAsync(code.Schluessel, geraet.Geraet)).Fehler.Should().BeNull();
    }

    [Fact]
    public async Task GleicheBezeichnung_BleibtUnterscheidbar()
    {
        var (erste, ersterCode) = await _umgebung.ZugangAnlegenAsync("Anna");
        var (zweite, zweiterCode) = await _umgebung.ZugangAnlegenAsync("Anna");

        (await _umgebung.Anmeldung().MitPinAsync(ersterCode.Pin, null)).Geraet!.Benutzer.KontoId.Should().Be(erste);
        (await _umgebung.Anmeldung().MitPinAsync(zweiterCode.Pin, null)).Geraet!.Benutzer.KontoId.Should().Be(zweite);
    }

    [Fact]
    public void JederFehler_HatEineEigeneMeldung()
    {
        Enum.GetValues<ZugangsFehler>().Select(f => f.Meldung()).Should().OnlyHaveUniqueItems()
            .And.AllSatisfy(m => m.Should().Contain("Turnierleitung"));
    }
}
