using FluentAssertions;
using Fussballturnierverwaltung.Application.Turnierbaum;

namespace Fussballturnierverwaltung.Tests.Turnierbaum;

/// <summary>Einpassen der Gesamtübersicht (#804, K5).</summary>
public class GesamtbaumEinpassungTests
{
    private const double KOPF = 32;
    private const double RAND = 16;

    [Fact]
    public void BreiterBaum_WirdAufDieBreiteVerkleinert_UndInDerHoeheGestreckt()
    {
        // Zoom 0,5 nach der Breite; sichtbar sind damit 1200 px Höhe: (1200 − 48) / (448 − 48) = 2,88.
        var einpassung = GesamtbaumEinpassung.Berechnen((1000, 600), (2000, 448), KOPF, RAND);

        einpassung.Streckung.Should().BeApproximately(2.88, 0.001);
        einpassung.Zoom.Should().BeApproximately(0.5, 0.001);
    }

    [Fact]
    public void KleinerBaum_BleibtInOriginalgroesse_StreckungHoechstensDreifach()
    {
        var einpassung = GesamtbaumEinpassung.Berechnen((1000, 900), (500, 148), KOPF, RAND);

        einpassung.Should().Be(new GesamtbaumEinpassung(3.0, 1.0));
    }

    [Fact]
    public void HoherBaum_WirdNichtGestaucht_DerZoomRichtetSichNachDerHoehe()
    {
        var einpassung = GesamtbaumEinpassung.Berechnen((1000, 400), (800, 800), KOPF, RAND);

        einpassung.Should().Be(new GesamtbaumEinpassung(1.0, 0.5));
    }

    [Fact]
    public void RiesigerBaum_ZoomtNichtUnterZwanzigProzent()
    {
        var einpassung = GesamtbaumEinpassung.Berechnen((300, 200), (4000, 4000), KOPF, RAND);

        einpassung.Zoom.Should().Be(GesamtbaumEinpassung.MIN_ZOOM);
    }
}
