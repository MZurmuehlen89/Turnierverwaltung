using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary>Punkte-Eingabe je Rangliste-Art (#729, K9).</summary>
public class RanglistenPunkteTests
{
    [Theory]
    [InlineData("119,519", 119.519)]
    [InlineData("8,5", 8.5)]
    [InlineData("12", 12)]
    [InlineData(" 2,831 ", 2.831)]
    public void Laender_NehmenBisZuDreiNachkommastellenMitKommaAn(string text, double erwartet) =>
        RanglistenPunkte.Lesen(text, RanglistenArt.Laender).Should().Be((decimal)erwartet);

    [Theory]
    [InlineData("1,2345")]
    [InlineData("1.234")]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData(null)]
    public void Laender_UngueltigOderLeer_ErgibtKeinePunkte(string? text) =>
        RanglistenPunkte.Lesen(text, RanglistenArt.Laender).Should().BeNull();

    [Theory]
    [InlineData("1234", 1234)]
    [InlineData("0", 0)]
    public void Mannschaften_NehmenGanzeZahlenAn(string text, int erwartet) =>
        RanglistenPunkte.Lesen(text, RanglistenArt.Mannschaften).Should().Be(erwartet);

    [Theory]
    [InlineData("1,5")]
    [InlineData("1.234")]
    [InlineData("x")]
    [InlineData("")]
    [InlineData("3000000000")]
    public void Mannschaften_KeineGanzzahl_ErgibtKeinePunkte(string text) =>
        RanglistenPunkte.Lesen(text, RanglistenArt.Mannschaften).Should().BeNull();

    [Fact]
    public void Formatieren_LaenderMitDreiStellen_MannschaftenOhneNachkomma()
    {
        RanglistenPunkte.Formatieren(119.519m, RanglistenArt.Laender).Should().Be("119,519");
        RanglistenPunkte.Formatieren(8.5m, RanglistenArt.Laender).Should().Be("8,500");
        RanglistenPunkte.Formatieren(1234m, RanglistenArt.Mannschaften).Should().Be("1234");
        RanglistenPunkte.Formatieren(null, RanglistenArt.Laender).Should().BeEmpty();
    }
}
