using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#816: Der Rundenart-Text kommt für beide Oberflächen aus derselben Stelle.</summary>
public class RundenTexteTests
{
    private static readonly Dictionary<Rundenart, string> Erwartet = new()
    {
        [Rundenart.Liga]             = "Liga",
        [Rundenart.Gruppenphase]     = "Gruppenphase",
        [Rundenart.TopfLiga]         = "Topf-Liga (Swiss-Modell)",
        [Rundenart.KoRunde]          = "K.o.-Runde",
        [Rundenart.SchweizerSystem]  = "Schweizer System",
        [Rundenart.Finale]           = "Finale",
        [Rundenart.SpielUmPlatzDrei] = "Spiel um Platz 3",
    };

    // Die Schlüsselmenge muss das Enum abdecken: eine neue Rundenart fiele sonst unbemerkt auf den Enum-Namen zurück.
    [Fact]
    public void JedeRundenart_HatIhrenAnzeigetext()
    {
        Erwartet.Keys.Should().BeEquivalentTo(Enum.GetValues<Rundenart>());
        Erwartet.Should().AllSatisfy(e => RundenTexte.Rundenart(e.Key).Should().Be(e.Value));
    }
}
