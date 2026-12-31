using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Regel-Schalter der Auslosung ohne Oberfläche (#785).</summary>
public class AuslosungsRegelnViewModelTests
{
    private const string SCHALTER = "Befehlsleiste.Regel.KeinGleichesLand";

    [Fact]
    public void Schalter_NachAbschlussGesperrt_NachZuruecksetzenFrei()
    {
        using var umgebung = new ViewModelUmgebung();
        var service = umgebung.Erzeugen<AuslosungService>();
        var regeln = new AuslosungsRegelnViewModel(service, () => new DbContextReentrancySchutz(), _ => Task.CompletedTask);
        var auslosung = NeueAuslosung(Rundenart.Gruppenphase, Auslosungsart.NachToepfen, [TopfMitTeams(1, 1, 4)], gruppenAnzahl: 1);

        Zeigen(regeln, auslosung);
        Schalter(regeln).SperrHinweis.Should().BeNull("die Auslosung ist noch in Vorbereitung");

        auslosung.Status = AuslosungsStatus.Abgeschlossen;
        Zeigen(regeln, auslosung);
        regeln.RibbonSchalter().Should().OnlyContain(s => s.SperrHinweis != null, "eine abgeschlossene Auslosung ist nicht änderbar");

        auslosung.Status = AuslosungsStatus.Vorbereitung;
        Zeigen(regeln, auslosung);
        Schalter(regeln).SperrHinweis.Should().BeNull("nach dem Zurücksetzen ist sie wieder offen");
    }

    private static void Zeigen(AuslosungsRegelnViewModel regeln, Auslosung auslosung) =>
        regeln.Zeigen(auslosung, [auslosung.TurnierRunde]);

    private static RibbonToggleAktion Schalter(AuslosungsRegelnViewModel regeln) =>
        regeln.RibbonSchalter().Single(s => s.AutomationId == SCHALTER);
}
