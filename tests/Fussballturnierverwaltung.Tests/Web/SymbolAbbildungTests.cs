using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Web.Symbole;
using Fussballturnierverwaltung.WinUi.Ribbon;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K5: Jeder Wert von <see cref="Symbol"/> hat ein Web-SVG und eine WinUI-Glyphe. Ein neuer Wert ohne
/// Abbildung fiele sonst erst auf, wenn eine Seite ihn zeigt (WinUI: Absturz beim Aufbau der Befehlsleiste).</summary>
public class SymbolAbbildungTests
{
    public static TheoryData<Symbol> AlleSymbole => [.. Enum.GetValues<Symbol>()];

    [Theory]
    [MemberData(nameof(AlleSymbole))]
    public void JedesSymbol_HatEinSvg(Symbol symbol) =>
        SymbolSvg.Inhalt(symbol).Should().StartWith("<path d=\"").And.EndWith("/>");

    [Theory]
    [MemberData(nameof(AlleSymbole))]
    public void JedesSymbol_HatEineGlypheOderEinenPfad(Symbol symbol)
    {
        if (SymbolGlyphen.Pfad(symbol) is { } pfad)
        {
            pfad.Should().StartWith("M");
            return;
        }

        var glyphe = SymbolGlyphen.Glyphe(symbol);

        glyphe.Should().HaveLength(1);
        glyphe[0].Should().BeInRange('', '', "Segoe Fluent Icons liegt im privaten Unicode-Bereich");
    }

    [Fact]
    public void KeineZweiSymbole_TeilenSichEinBild()
    {
        var symbole = Enum.GetValues<Symbol>();

        symbole.Select(SymbolSvg.Inhalt).Should().OnlyHaveUniqueItems();
        symbole.Select(s => SymbolGlyphen.Pfad(s) ?? SymbolGlyphen.Glyphe(s)).Should().OnlyHaveUniqueItems();
    }
}
