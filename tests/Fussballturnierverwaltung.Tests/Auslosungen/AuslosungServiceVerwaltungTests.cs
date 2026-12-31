using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Anlegen, Bearbeiten und Töpfe verkleinern im <see cref="AuslosungService"/> (#618): die Sperre „eine Runde,
/// eine Auslosung“ (#320) und was an einer abgeschlossenen Auslosung unverändert bleibt.</summary>
public class AuslosungServiceVerwaltungTests
{
    private const int INSTANZ = 42;
    private const int RUNDE = 7;

    private readonly FakeAuslosungRepository _repo = new();
    private readonly AuslosungService _service;

    public AuslosungServiceVerwaltungTests() => _service = AuslosungDienste.Service(_repo);

    private static AuslosungErstellenEingabe Eingabe(int instanz, int runde) =>
        new(instanz, runde, "Neu", Auslosungsart.Zufall, IstAutomatisch: false);

    private Auslosung Gespeichert(AuslosungsStatus status, params Lostopf[] toepfe)
    {
        var auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, toepfe);
        auslosung.Status = status;
        _repo.Speichern(auslosung);
        return auslosung;
    }

    // ── Erstellen: eine Runde, eine Auslosung ─────────────────────────────────

    [Fact]
    public async Task Erstellen_RundeHatSchonEineAuslosung_Fehler()
    {
        Gespeichert(AuslosungsStatus.Vorbereitung);

        var erstellen = () => _service.ErstellenAsync(Eingabe(INSTANZ, RUNDE));

        await erstellen.Should().ThrowAsync<KonfliktException>("die Oberfläche bietet die Runde nicht mehr an, also war jemand schneller");
        (await _repo.AlleFindenAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Erstellen_AndereRundeDerInstanz_Erlaubt()
    {
        Gespeichert(AuslosungsStatus.Vorbereitung);

        var neue = await _service.ErstellenAsync(Eingabe(INSTANZ, RUNDE + 1));

        neue.TurnierRundeId.Should().Be(RUNDE + 1);
    }

    [Fact]
    public async Task Erstellen_GleicheRundenNummerInAndererInstanz_Erlaubt()
    {
        Gespeichert(AuslosungsStatus.Vorbereitung);

        var neue = await _service.ErstellenAsync(Eingabe(INSTANZ + 1, RUNDE));

        neue.TurnierInstanzId.Should().Be(INSTANZ + 1);
    }

    // ── Bearbeiten ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bearbeiten_AbgeschlosseneAuslosung_FehlerUndNichtsGeaendert()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Abgeschlossen);
        var alterName = auslosung.Name;

        var bearbeiten = () => _service.BearbeitenAsync(
            auslosung.Id, "neu", Auslosungsart.Zufall, Gruppenposition.Topf1Fest);

        await bearbeiten.Should().ThrowAsync<InvalidOperationException>().WithMessage("*abgeschlossene Auslosung*");
        auslosung.Name.Should().Be(alterName);
        auslosung.Auslosungsart.Should().Be(Auslosungsart.NachToepfen);
        auslosung.Gruppenposition.Should().NotBe(Gruppenposition.Topf1Fest);
    }

    [Fact]
    public async Task Bearbeiten_OffeneAuslosung_UebernimmtAlleDreiWerte()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung);

        await _service.BearbeitenAsync(auslosung.Id, "  neu  ", Auslosungsart.Zufall, Gruppenposition.Topf1Fest);

        auslosung.Name.Should().Be("neu");
        auslosung.Auslosungsart.Should().Be(Auslosungsart.Zufall);
        auslosung.Gruppenposition.Should().Be(Gruppenposition.Topf1Fest);
    }

    // ── Lostöpfe verkleinern ──────────────────────────────────────────────────

    [Fact]
    public async Task LostoepfeSynchronisieren_Verkleinern_EntferntLeereToepfeVonHinten()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung,
            TopfMitTeams(1, 1, 2), Topf(2), Topf(3));

        await _service.LostoepfeSynchronisierenAsync(auslosung.Id, 1);

        auslosung.Lostoepfe.Select(l => l.Reihenfolge).Should().Equal(1);
    }

    [Fact]
    public async Task LostoepfeSynchronisieren_ErsterWegfallenderTopfGefuellt_FehlerUndAllesBleibt()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung,
            TopfMitTeams(1, 1, 2), TopfMitTeams(2, 5, 2), Topf(3));

        var verkleinern = () => _service.LostoepfeSynchronisierenAsync(auslosung.Id, 1);

        await verkleinern.Should().ThrowAsync<InvalidOperationException>().WithMessage("*enthält noch Teams*");
        auslosung.Lostoepfe.Select(l => l.Reihenfolge).Should().BeEquivalentTo([1, 2, 3]);
    }

    [Fact]
    public async Task LostoepfeSynchronisieren_LeererTopfVorGefuelltem_FehlerUndAllesBleibt()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung,
            TopfMitTeams(1, 1, 2), Topf(2), TopfMitTeams(3, 5, 2));

        var verkleinern = () => _service.LostoepfeSynchronisierenAsync(auslosung.Id, 1);

        await verkleinern.Should().ThrowAsync<InvalidOperationException>().WithMessage("*enthält noch Teams*");
        auslosung.Lostoepfe.Select(l => l.Reihenfolge).Should().BeEquivalentTo([1, 2, 3]);
    }

    [Fact]
    public async Task LostoepfeSynchronisieren_NullToepfe_Fehler()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung, TopfMitTeams(1, 1, 2));

        var synchronisieren = () => _service.LostoepfeSynchronisierenAsync(auslosung.Id, 0);

        await synchronisieren.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Mindestens 1 Lostopf*");
    }

    // ── Obergrenze (#862) ─────────────────────────────────────────────────────

    [Fact]
    public async Task LostoepfeSynchronisieren_Obergrenze_IstErlaubtEinsMehrNicht()
    {
        var auslosung = Gespeichert(AuslosungsStatus.Vorbereitung);

        await _service.LostoepfeSynchronisierenAsync(auslosung.Id, 32);
        var zuViele = () => _service.LostoepfeSynchronisierenAsync(auslosung.Id, 33);

        await zuViele.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Höchstens 32 Lostöpfe*");
        auslosung.Lostoepfe.Should().HaveCount(32);
    }
}
