using FluentAssertions;

namespace GuiTest.Framework.Tests;

public class CodeSequenceTests
{
    /// <summary>#703: Zufällige Codes aus 256 Werten trafen sich gelegentlich und verletzten den eindeutigen Index.</summary>
    [Fact]
    public void Next_LiefertJedenDer256CodesGenauEinmal()
    {
        var folge = new CodeSequence("9");

        var codes = Enumerable.Range(0, 256).Select(_ => folge.Next()).ToList();

        codes.Should().OnlyHaveUniqueItems();
        codes.Should().OnlyContain(c => c.Length == 3 && c.StartsWith('9'));
    }

    [Fact]
    public void Next_NachDemLetztenCode_ScheitertStattZuWiederholen()
    {
        var folge = new CodeSequence("9");
        for (int i = 0; i < 256; i++) folge.Next();

        var aktion = () => folge.Next();

        aktion.Should().Throw<InvalidOperationException>().WithMessage("*'9'*");
    }
}
