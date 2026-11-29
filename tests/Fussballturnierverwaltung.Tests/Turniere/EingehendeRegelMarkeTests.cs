using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;

namespace Fussballturnierverwaltung.Tests.Turniere;

/// <summary>Wann eine Runde in der Liste die Marke „Regel“ trägt (#724): nur bei einem Block mit Quelle.</summary>
public class EingehendeRegelMarkeTests
{
    [Fact]
    public void K1_BlockOhneQuelle_IstKeineRegel() =>
        UebergangsVorschlaege.HatEingehendeRegel(2, [new UebergangsblockKopf(null, 2)]).Should().BeFalse();

    [Fact]
    public void K2_BlockMitQuelle_IstEineRegel() =>
        UebergangsVorschlaege.HatEingehendeRegel(2, [new UebergangsblockKopf(1, 2)]).Should().BeTrue();

    [Fact]
    public void ErsteRunde_HatNie_EineEingehendeRegel() =>
        UebergangsVorschlaege.HatEingehendeRegel(1, [new UebergangsblockKopf(2, 1)]).Should().BeFalse();

    [Fact]
    public void BlockEinerAnderenZielrunde_Zaehlt_Nicht() =>
        UebergangsVorschlaege.HatEingehendeRegel(2, [new UebergangsblockKopf(1, 3)]).Should().BeFalse();

    [Fact]
    public void BlockMitGleicherQuelleUndZiel_IstKeineRegel() =>
        UebergangsVorschlaege.HatEingehendeRegel(2, [new UebergangsblockKopf(2, 2)]).Should().BeFalse();
}
