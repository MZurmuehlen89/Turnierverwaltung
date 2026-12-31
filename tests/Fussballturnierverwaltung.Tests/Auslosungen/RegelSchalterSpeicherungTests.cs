using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Regel-Schalter samt Zurücksetzen nach Speicherfehler (#714, #705): Das Ergebnis sagt, welche
/// Gegenregeln gespeichert abgehakt sind und ob die angeklickte Regel gespeichert wurde.</summary>
public class RegelSchalterSpeicherungTests
{
    private const AuslosungsRegelArt LOS      = AuslosungsRegelArt.HeimrechtNachLos;
    private const AuslosungsRegelArt SETZLISTE = AuslosungsRegelArt.HeimrechtNachSetzliste;
    private const AuslosungsRegelArt ANDERE   = AuslosungsRegelArt.KeinGleichesLand;

    private sealed class FehlerBeiAktualisierenRepository : FakeAuslosungRepository
    {
        public int FehlerAbAufruf { get; set; } = int.MaxValue;
        private int _aufrufe;

        public override Task AktualisierenAsync(Auslosung e, CancellationToken ct = default) =>
            ++_aufrufe >= FehlerAbAufruf ? throw new InvalidOperationException("Speichern fehlgeschlagen") : base.AktualisierenAsync(e, ct);
    }

    private readonly FehlerBeiAktualisierenRepository _repo = new();
    private readonly Auslosung _auslosung;
    private readonly RegelSchalterSpeicherung _speicherung;

    public RegelSchalterSpeicherungTests()
    {
        _auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, [TopfMitTeams(1, 1, 2), TopfMitTeams(2, 3, 2)]);
        foreach (var art in new[] { LOS, ANDERE })
            _auslosung.Regeln.Add(new AuslosungsRegel { AuslosungId = _auslosung.Id, Regelart = art, Beschreibung = "x", IstAktiv = true });
        _repo.Speichern(_auslosung);
        _speicherung = new RegelSchalterSpeicherung(AuslosungDienste.Service(_repo));
    }

    private bool Aktiv(AuslosungsRegelArt art) => _auslosung.Regeln.Any(r => r.Regelart == art && r.IstAktiv);

    [Fact]
    public async Task Aktivieren_Erfolg_HaktSichAusschliessendeRegelAbUndSpeichert()
    {
        var ergebnis = await _speicherung.SpeichernAsync(_auslosung.Id, SETZLISTE, true, [LOS, ANDERE]);

        ergebnis.Gespeichert.Should().BeTrue();
        ergebnis.Abgehakt.Should().Equal(LOS);
        Aktiv(LOS).Should().BeFalse();
        Aktiv(SETZLISTE).Should().BeTrue();
    }

    [Fact]
    public async Task Aktivieren_RegelOhneAusschluss_LaesstAndereAktiveUnberuehrt()
    {
        var ergebnis = await _speicherung.SpeichernAsync(_auslosung.Id, AuslosungsRegelArt.HeimrechtFuerUnterklassige, true, [ANDERE]);

        ergebnis.Abgehakt.Should().BeEmpty();
        Aktiv(ANDERE).Should().BeTrue();
    }

    [Fact]
    public async Task Aktivieren_SpeichernDerNeuenRegelScheitert_GegenregelBleibtAbgehaktUndFehlerGemeldet()
    {
        _repo.FehlerAbAufruf = 2; // 1. Aufruf: Gegenregel abhaken, 2.: die angeklickte Regel

        var ergebnis = await _speicherung.SpeichernAsync(_auslosung.Id, SETZLISTE, true, [LOS]);

        ergebnis.Gespeichert.Should().BeFalse();
        ergebnis.Fehler!.Message.Should().Be("Speichern fehlgeschlagen");
        ergebnis.Abgehakt.Should().Equal(LOS);
    }

    [Fact]
    public async Task Aktivieren_AbhakenDerGegenregelScheitert_NichtsAbgehakt()
    {
        _repo.FehlerAbAufruf = 1;

        var ergebnis = await _speicherung.SpeichernAsync(_auslosung.Id, SETZLISTE, true, [LOS]);

        ergebnis.Gespeichert.Should().BeFalse();
        ergebnis.Abgehakt.Should().BeEmpty();
    }

    [Fact]
    public async Task Deaktivieren_AbgeschlosseneAuslosung_NichtGespeichertMitMeldungDesService()
    {
        _auslosung.Status = AuslosungsStatus.Abgeschlossen;

        var ergebnis = await _speicherung.SpeichernAsync(_auslosung.Id, LOS, false, [LOS]);

        ergebnis.Gespeichert.Should().BeFalse();
        ergebnis.Fehler!.Message.Should().Contain("nicht geändert");
        Aktiv(LOS).Should().BeTrue();
    }
}
