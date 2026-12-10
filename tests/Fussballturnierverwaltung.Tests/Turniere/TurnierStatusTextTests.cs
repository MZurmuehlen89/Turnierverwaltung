using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Turniere;

public class TurnierStatusTextTests
{
    [Theory]
    [InlineData(TurnierStatus.Geplant, "Geplant")]
    [InlineData(TurnierStatus.Auslosung, "Auslosung")]
    [InlineData(TurnierStatus.Laufend, "Laufend")]
    [InlineData(TurnierStatus.Abgeschlossen, "Abgeschlossen")]
    [InlineData(TurnierStatus.Abgebrochen, "Abgebrochen")]
    [InlineData(TurnierStatus.Vorlage, "Vorlage")]
    public void StatusAnzeigeName_Wortlaut(TurnierStatus status, string erwartet)
        => TurnierStatusText.StatusAnzeigeName(status).Should().Be(erwartet);

    [Fact]
    public void StatusAnzeigeName_JederStatusHatEinenEigenenText()
        => Enum.GetValues<TurnierStatus>()
            .Select(TurnierStatusText.StatusAnzeigeName).Distinct().Should().HaveCount(Enum.GetValues<TurnierStatus>().Length);
}
