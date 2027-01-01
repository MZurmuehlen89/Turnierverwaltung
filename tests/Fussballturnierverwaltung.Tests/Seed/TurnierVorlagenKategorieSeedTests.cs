using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>#551 K10: Auf einer frischen Datenbank stehen die vier Klubwettbewerbe in ihrer Kategorie.</summary>
public class TurnierVorlagenKategorieSeedTests
{
    [Fact]
    public void Klubwettbewerb_SindGenauDieVierWettbewerbe() =>
        TurnierVorlagenSeedDaten.Erstellen().Where(v => v.Kategorie == TurnierKategorie.Klubwettbewerb)
            .Select(v => v.Name).Distinct().Should().BeEquivalentTo(
                "UEFA Champions League", "UEFA Europa League", "UEFA Conference League", "FIFA Klub-WM");
}
