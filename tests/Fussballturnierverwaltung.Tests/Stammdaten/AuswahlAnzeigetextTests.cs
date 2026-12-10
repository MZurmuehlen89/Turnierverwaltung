using FluentAssertions;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Stammdaten;

/// <summary>#778: Der UIA-Name eines noch nicht angezeigten Listeneintrags ist <c>ToString()</c> des gebundenen
/// Objekts. Die GUI-Tests finden einen Eintrag in einer langen Auswahlliste darüber exakt, ohne die Liste zu
/// realisieren — dafür muss <c>ToString()</c> den Anzeigetext liefern.</summary>
public class AuswahlAnzeigetextTests
{
    [Fact]
    public void Land_ToString_IstDerName() =>
        new Land { Name = "Spanien" }.ToString().Should().Be("Spanien");

    [Fact]
    public void MannschaftAuswahl_ToString_IstDerName() =>
        new MannschaftAuswahl(4, "Spanien", Mannschaftsart.Nationalmannschaft, 4, 2).ToString().Should().Be("Spanien");

    [Fact]
    public void TurnierInstanz_ToString_ZeigtNameUndVariante() =>
        new TurnierInstanz { Name = "FIFA WM", Variante = "32 Teams · 1998–2022" }.ToString()
            .Should().Be("FIFA WM 32 Teams · 1998–2022");

    [Fact]
    public void TurnierInstanz_ToString_OhneVarianteNurDerName() =>
        new TurnierInstanz { Name = "Mini-Turnier" }.ToString().Should().Be("Mini-Turnier");
}
