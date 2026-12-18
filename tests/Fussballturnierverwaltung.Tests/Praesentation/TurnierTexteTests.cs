using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#799: Kategorie und Listen-Untertitel kommen für beide Oberflächen aus derselben Stelle.</summary>
public class TurnierTexteTests
{
    [Fact]
    public void JedeKategorie_HatEinenEigenenNamen()
    {
        var namen = Enum.GetValues<TurnierKategorie>().Select(TurnierTexte.Kategorie).ToList();

        namen.Should().OnlyContain(n => !string.IsNullOrWhiteSpace(n)).And.OnlyHaveUniqueItems();
        TurnierTexte.Kategorie(TurnierKategorie.KleinesTurnier).Should().Be("Kleines Turnier");
    }

    [Theory]
    [InlineData(TurnierStatus.Vorlage, "32 Teams · 1998–2022", "", "32 Teams · 1998–2022")]
    [InlineData(TurnierStatus.Vorlage, "  ", "", "Vorlage")]
    [InlineData(TurnierStatus.Geplant, "egal", "2026", "Geplant · 2026")]
    public void ListenUntertitel_ZeigtBeiVorlagenDieVariante_SonstStatusUndSaison(
        TurnierStatus status, string variante, string saison, string erwartet)
    {
        var instanz = new TurnierInstanz { Status = status, Variante = variante, SaisonOderJahr = saison };

        TurnierTexte.ListenUntertitel(instanz).Should().Be(erwartet);
    }
}
