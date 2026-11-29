using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

public class AuslosungAnzeigeTexteTests
{
    [Fact]
    public void RegelnGesperrtHinweis_Abgeschlossen_NenntZuruecksetzen()
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(AuslosungsStatus.Abgeschlossen)
            .Should().Be("Auslosung ist abgeschlossen – zum Ändern zurücksetzen");

    [Fact]
    public void RegelnGesperrtHinweis_Abgebrochen_NenntNichtMehrAenderbar()
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(AuslosungsStatus.Abgebrochen)
            .Should().Be("Auslosung ist abgebrochen – Regeln sind nicht mehr änderbar");

    [Theory]
    [InlineData(AuslosungsStatus.Vorbereitung)]
    [InlineData(AuslosungsStatus.Laufend)]
    public void RegelnGesperrtHinweis_AenderbarerStatus_KeinHinweis(AuslosungsStatus status)
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(status).Should().BeNull();
}
