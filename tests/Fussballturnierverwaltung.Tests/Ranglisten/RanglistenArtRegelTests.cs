using FluentAssertions;
using Fussballturnierverwaltung.Application.Ranglisten;

namespace Fussballturnierverwaltung.Tests.Ranglisten;

/// <summary>Regel „Art wählbar“ (#729, K7).</summary>
public class RanglistenArtRegelTests
{
    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, 0, false)]
    [InlineData(false, 5, false)]
    public void Waehlbar_NurBeimAnlegenMitLeererListe(bool neu, int anzahl, bool erwartet) =>
        RanglistenArtRegel.Waehlbar(neu, anzahl).Should().Be(erwartet);
}
