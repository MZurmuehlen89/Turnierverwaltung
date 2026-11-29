using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Eine abgebrochene Auslosung lässt sich weder durchführen noch von Hand abschließen (#712) — dieselbe Sperre
/// wie bei Regeln und Lostöpfen (#706) und wie in der Oberfläche (<c>IstBearbeitbar</c>).</summary>
public class AuslosungServiceAbgebrochenTests
{
    private readonly FakeAuslosungRepository _repo = new();
    private readonly AuslosungService _service;

    public AuslosungServiceAbgebrochenTests() => _service = AuslosungDienste.Service(_repo);

    private Auslosung Abgebrochene(Auslosungsart art)
    {
        var auslosung = NeueAuslosung(Rundenart.KoRunde, art, [TopfMitTeams(1, 1, 2), TopfMitTeams(2, 3, 2)]);
        auslosung.Status = AuslosungsStatus.Abgebrochen;
        _repo.Speichern(auslosung);
        return auslosung;
    }

    [Fact]
    public async Task Ausfuehren_AbgebrocheneAuslosung_Fehler()
    {
        var auslosung = Abgebrochene(Auslosungsart.NachToepfen);

        var ausfuehren = () => _service.AusfuehrenAsync(auslosung.Id);

        await ausfuehren.Should().ThrowAsync<InvalidOperationException>().WithMessage("*abgebrochen*");
        _repo.GespeicherteErgebnisse.Should().BeNull();
    }

    [Fact]
    public async Task ZiehungStarten_AbgebrocheneAuslosung_Fehler()
    {
        var auslosung = Abgebrochene(Auslosungsart.Manuell);

        var starten = () => _service.ZiehungStartenAsync(auslosung.Id);

        await starten.Should().ThrowAsync<InvalidOperationException>().WithMessage("*abgebrochen*");
    }

    [Fact]
    public async Task ManuelleErgebnisseAbschliessen_AbgebrocheneAuslosung_Fehler()
    {
        var auslosung = Abgebrochene(Auslosungsart.Manuell);
        var paarungen = new List<ManuellePaarungEingabe> { new(1, null, 3, null, PaarungsNummer: 1) };

        var abschliessen = () => _service.ManuelleErgebnisseAbschliessenAsync(auslosung.Id, paarungen);

        await abschliessen.Should().ThrowAsync<InvalidOperationException>().WithMessage("*abgebrochen*");
        _repo.GespeicherteErgebnisse.Should().BeNull();
        auslosung.Status.Should().Be(AuslosungsStatus.Abgebrochen);
    }
}
