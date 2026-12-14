using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#794: Jedes Entscheidungsverfahren hat einen eigenen Anzeigenamen in beiden Oberflächen.</summary>
public class VerfahrenTexteTests
{
    [Fact]
    public void JedesVerfahren_HatEinenEigenenNamen()
    {
        var namen = Enum.GetValues<VerfahrenArt>().Select(VerfahrenTexte.Name).ToList();

        namen.Should().OnlyContain(n => !string.IsNullOrWhiteSpace(n)).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void Name_SchreibtDeutsch()
    {
        VerfahrenTexte.Name(VerfahrenArt.Elfmeterschiessen).Should().Be("Elfmeterschießen");
        VerfahrenTexte.Name(VerfahrenArt.VerlaengerungKlassisch).Should().Be("Verlängerung (klassisch)");
    }
}
