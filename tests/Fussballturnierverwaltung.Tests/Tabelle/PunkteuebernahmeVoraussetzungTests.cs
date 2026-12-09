using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>#725 K4: die gemeinsame Bedingung der Punkteübernahme für Rundenformular und Übergangsregel-Validator.</summary>
public class PunkteuebernahmeVoraussetzungTests
{
    [Theory]
    [InlineData(Rundenart.Liga, Rundenart.Liga)]
    [InlineData(Rundenart.Gruppenphase, Rundenart.Liga)]
    [InlineData(Rundenart.TopfLiga, Rundenart.SchweizerSystem)]
    public void TabelleAusGenauEinerTabellenrunde_IstMoeglich(Rundenart ziel, Rundenart quelle) =>
        PunkteuebernahmeVoraussetzung.Pruefen(ziel, [quelle]).Should().BeNull();

    [Fact]
    public void ZielOhneTabelle_GehtVorAllenAnderenHindernissen() =>
        PunkteuebernahmeVoraussetzung.Pruefen(Rundenart.KoRunde, [Rundenart.KoRunde, Rundenart.Liga])
            .Should().Be(PunkteuebernahmeHindernis.ZielOhneTabelle);

    [Fact]
    public void OhneQuelle_FehltDieEineQuelle() =>
        PunkteuebernahmeVoraussetzung.Pruefen(Rundenart.Liga, [])
            .Should().Be(PunkteuebernahmeHindernis.NichtGenauEineQuelle);

    [Fact]
    public void ZweiQuellen_SindNichtGenauEine_AuchWennBeideTabellenHaben() =>
        PunkteuebernahmeVoraussetzung.Pruefen(Rundenart.Liga, [Rundenart.Liga, Rundenart.Gruppenphase])
            .Should().Be(PunkteuebernahmeHindernis.NichtGenauEineQuelle);

    [Fact]
    public void QuelleOhneTabelle_IstDasLetzteHindernis() =>
        PunkteuebernahmeVoraussetzung.Pruefen(Rundenart.Liga, [Rundenart.KoRunde])
            .Should().Be(PunkteuebernahmeHindernis.QuelleOhneTabelle);
}
