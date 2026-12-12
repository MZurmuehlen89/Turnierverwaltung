using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Teilnehmerpool (#576): Conference League mit der Landesquote „Deutschland · 4“, der Pool ist vorbelegt. Ein
/// Klick auf die Quote filtert auf das Land (#573). Ein Verein per Doppelklick heraus: Der Reiterwechsel fragt, ob der
/// geänderte Pool verworfen werden soll, „Automatisch befüllen“ ist gesperrt und der Reiter Lostöpfe weist darauf hin. Ein
/// Verein per Doppelklick hinein, und die Automatik ist wieder frei; „Neu vorbelegen“ stellt nach einem weiteren
/// Herausnehmen den Vorschlag wieder her (#662). Stand der Quoten, Mängeltext, zweiter Klick und die Listen des Filters
/// prüft <c>TeilnehmerpoolViewModelTests</c> (#782). Eigene Klasse und damit eigene App-Sitzung, weil das Anlegen mit
/// ungespeicherten Quoten abbrechen kann.</summary>
public sealed class TeilnehmerpoolTests(TurnierverwaltungApp app)
    : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string LAND = "Deutschland";
    private const string GESAMT = "Gesamt";
    private const string VOLL = "36 / 36";

    [Fact]
    public void Pool_VorbelegtTauschenPerDoppelklick_SperreBisDieQuoteWiederStimmt()
    {
        var (turnier, _) = QuotenTurnier.Anlegen(app, KontingentTurnier.VORLAGE, KontingentTurnier.VARIANTE, quoten =>
        {
            quoten.LandHinzufuegen();
            quoten.LandWaehlen(0, LAND);
            quoten.AnzahlSetzen(0, 4);
        });
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen("Ligaphase");
        auslosung.TeilnehmerpoolOeffnen();

        auslosung.Quote(GESAMT).Should().Be(VOLL, "der Pool ist aus den Ranglisten vorbelegt");

        auslosung.QuoteAnklicken(LAND);
        KontingentTurnier.Abwarten(() => auslosung.LandFilter == LAND);
        auslosung.LandFilter.Should().Be(LAND, "der Klick auf die Quote filtert auf das Land");
        string heraus = auslosung.ErstesAusPoolNehmen();
        KontingentTurnier.Abwarten(() => auslosung.Quote(GESAMT) == "35 / 36");
        auslosung.Quote(GESAMT).Should().Be("35 / 36", "'{0}' hat den Pool verlassen", heraus);
        auslosung.PoolMeldungen.Should().Be(1, "was dem Pool fehlt, steht nur einmal da (#593)");
        auslosung.ReiterwechselAbbrechen("Statistik");
        auslosung.Quote(GESAMT).Should().Be("35 / 36", "nach abgelehnter Rückfrage bleibt der geänderte Pool stehen");
        auslosung.AutomatischBefuellenMoeglich().Should().BeFalse("die Automatik wartet, bis der Pool seine Quoten erfüllt");
        auslosung.LostoepfeOeffnen();
        auslosung.PoolHinweis.Should().NotBeEmpty("der Reiter Lostöpfe weist auf den Pool hin");
        auslosung.PoolMeldungen.Should().Be(1, "auch im Reiter Lostöpfe nur eine Meldung");

        auslosung.TeilnehmerpoolOeffnen();
        string hinein = auslosung.ErstesInPoolAufnehmen();
        KontingentTurnier.Abwarten(() => auslosung.Quote(GESAMT) == VOLL);
        auslosung.Quote(GESAMT).Should().Be(VOLL, "'{0}' ist in den Pool gekommen", hinein);
        auslosung.AutomatischBefuellenMoeglich().Should().BeTrue("der Pool erfüllt seine Quoten wieder");

        // „Neu vorbelegen“ (#662 K4): eine von Hand geänderte Auswahl wird verworfen, der Vorschlag steht wieder da
        string nochmalHeraus = auslosung.ErstesAusPoolNehmen();
        KontingentTurnier.Abwarten(() => auslosung.Quote(GESAMT) == "35 / 36");
        auslosung.PoolNeuVorbelegen();
        KontingentTurnier.Abwarten(() => auslosung.Quote(GESAMT) == VOLL);
        auslosung.Quote(GESAMT).Should().Be(VOLL, "der Vorschlag ersetzt die Auswahl ohne '{0}'", nochmalHeraus);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
