using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;

namespace Fussballturnierverwaltung.Tests.Seed;

/// <summary>#862: Alle mitgelieferten Vorlagen liegen innerhalb der Obergrenzen.</summary>
public class ObergrenzenSeedTests
{
    [Fact]
    public void AlleVorlagen_HaltenDieObergrenzen()
    {
        foreach (var vorlage in TurnierVorlagenSeedDaten.Erstellen())
        {
            (vorlage.ZielMannschaftsanzahl ?? 0).Should().BeLessThanOrEqualTo(Obergrenzen.MANNSCHAFTEN, vorlage.Name);
            vorlage.Runden.Should().HaveCountLessThanOrEqualTo(Obergrenzen.RUNDEN, vorlage.Name);
            foreach (var runde in vorlage.Runden)
            {
                runde.EingangsMannschaftsanzahl.Should().BeLessThanOrEqualTo(Obergrenzen.MANNSCHAFTEN, vorlage.Name);
                runde.AusgangsMannschaftsanzahl.Should().BeLessThanOrEqualTo(Obergrenzen.MANNSCHAFTEN, vorlage.Name);
                (runde.GruppenAnzahl ?? 0).Should().BeLessThanOrEqualTo(Obergrenzen.GRUPPEN, vorlage.Name);
                (RundenKonfiguration.AusJson(runde.KonfigurationJson).AnzahlSpieltage ?? 0)
                    .Should().BeLessThanOrEqualTo(Obergrenzen.SPIELTAGE, vorlage.Name);
            }
        }
    }
}
