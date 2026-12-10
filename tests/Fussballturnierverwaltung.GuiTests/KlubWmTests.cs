using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>FIFA Klub-WM aus der Vorlage (#581): Die Vorlage verlangt je Kontinentalverband eine Mindestzahl Vereine
/// (#574). Der Teilnehmerpool füllt sie aus den Vereinsranglisten der Verbände – für Ozeanien erst, seit es dort Vereine
/// gibt (vorher war die Vorlage gesperrt). Die Gruppenphase hat keine Standard-Rangliste; nach einer gewählten
/// Rangliste befüllt die Automatik die Töpfe, und die Auslosung lässt sich durchführen. Die Verteilung je Verband prüft
/// <c>VorlagenAuslosungTests</c> als Unit-Test (#774).</summary>
public sealed class KlubWmTests(TurnierverwaltungApp app)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string RUNDE = "Gruppenphase";
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    [Fact]
    public void KlubWm_PoolErfuelltJedeVerbandsquote_AutomatikBefuelltUndLost()
    {
        string name = app.Hauptfenster.TurnierAusVorlageErstellen("FIFA Klub-WM", "32 Teams · ab 2025");
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen(name);

        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(RUNDE);
        auslosung.TeilnehmerpoolOeffnen();
        auslosung.Quote("Gesamt").Should().Be("32 / 32", "der Pool ist aus den Vereinsranglisten der Verbände vorbelegt");
        auslosung.PoolMaengel.Should().BeEmpty("jeder Verband hat genug Vereine in seiner Vereinsrangliste");

        auslosung.LostoepfeOeffnen();
        auslosung.RanglisteWaehlen(RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();
        auslosung.Status.Should().Be(AuslosungReiter.ABGESCHLOSSEN);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
