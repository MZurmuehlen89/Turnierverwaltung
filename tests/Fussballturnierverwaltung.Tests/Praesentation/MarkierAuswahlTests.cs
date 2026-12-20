using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Tests.Praesentation;

public class MarkierAuswahlTests
{
    [Fact]
    public void Ziel_EinMarkiertesElement_WirktAufAlleMarkierten() =>
        MarkierAuswahl.Ziel([1, 2, 3], angeklickt: 2).Should().Equal(1, 2, 3);

    [Fact]
    public void Ziel_EinNichtMarkiertesElement_WirktNurAufDieses() =>
        MarkierAuswahl.Ziel([1, 2], angeklickt: 3).Should().Equal(3);
}
