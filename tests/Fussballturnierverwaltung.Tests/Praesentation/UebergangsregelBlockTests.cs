using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#862: Die Standardzeilen eines Übergangsblocks entstehen je Gruppe bzw. Spiel.</summary>
public class UebergangsregelBlockTests
{
    [Theory]
    [InlineData(Rundenart.Gruppenphase, 256, 64, 64)]
    [InlineData(Rundenart.Gruppenphase, 256, 65, 0)]
    [InlineData(Rundenart.KoRunde, 256, null, 128)]
    [InlineData(Rundenart.KoRunde, 258, null, 0)]
    public void Standardzeilen_NurBisZurObergrenze(Rundenart art, int eingang, int? gruppen, int zeilen)
    {
        var quelle = new RundeZeile
        {
            Rundenart = art, EingangsMannschaftsanzahl = eingang, AusgangsMannschaftsanzahl = 64, GruppenAnzahl = gruppen
        };

        UebergangsregelBlock.NeuLeer(quelle, ziel: null).Zeilen.Should().HaveCount(zeilen);
    }
}
