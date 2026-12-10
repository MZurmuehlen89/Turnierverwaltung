using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Die Ergebnisleiste des Spielplans (#391, #402): wann „Speichern“ möglich ist. Vorher nur über die GUI-Tests
/// (Ergebnisleiste, Wiederholungsspiel, Platzhalter) zu prüfen.</summary>
public class ErgebnisFormularViewModelTests
{
    private static ErgebnisFormularViewModel KoSpiel(params VerfahrenArt[] verfahren)
    {
        var runde = new TurnierRunde { Id = 1, Rundenart = Rundenart.KoRunde };
        var spiel = new Spiel { Id = 1, Spielnummer = 1, TurnierRundeId = 1, HeimMannschaftId = 10, AuswaertsMannschaftId = 20 };
        var formular = new ErgebnisFormularViewModel();
        formular.ErlaubteVerfahrenSetzen(verfahren);
        formular.AusFuellenMit(spiel, runde, [runde], "", hinspielTore: null);
        return formular;
    }

    [Fact]
    public void GoldenGoal_ZweiToreInDerVerlaengerung_SperrtSpeichern()
    {
        var formular = KoSpiel(VerfahrenArt.GoldenGoal, VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";
        formular.HeimToreVerlaengerung = "3";
        formular.AuswaertsToreVerlaengerung = "1";

        formular.EingabeFehler.Should().Contain("Golden Goal");
        formular.KannSpeichern.Should().BeFalse();
    }

    [Fact]
    public void GoldenGoal_EinTorInDerVerlaengerung_ErlaubtSpeichern()
    {
        var formular = KoSpiel(VerfahrenArt.GoldenGoal, VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";
        formular.HeimToreVerlaengerung = "2";
        formular.AuswaertsToreVerlaengerung = "1";

        formular.EingabeFehler.Should().BeNull();
        formular.KannSpeichern.Should().BeTrue();
    }

    [Fact]
    public void Verlaengerung_UnterDemStandNach90Minuten_SperrtSpeichern()
    {
        var formular = KoSpiel(VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";
        formular.HeimToreVerlaengerung = "0";
        formular.AuswaertsToreVerlaengerung = "1";

        formular.EingabeFehler.Should().Contain("nicht unter dem Stand nach 90 Minuten");
        formular.KannSpeichern.Should().BeFalse();
    }

    [Fact]
    public void Platzhalterspiel_KannNichtGespeichertWerden()
    {
        var runde = new TurnierRunde { Id = 1, Rundenart = Rundenart.KoRunde };
        var spiel = new Spiel { Id = 1, Spielnummer = 1, TurnierRundeId = 1, HeimMannschaftId = null, HeimPlatzhalterName = "Sieger 1" };
        var formular = new ErgebnisFormularViewModel();

        formular.AusFuellenMit(spiel, runde, [runde], "", hinspielTore: null);

        formular.IstPlatzhalterSpiel.Should().BeTrue();
        formular.KannSpeichern.Should().BeFalse();
    }

    [Fact]
    public void Eingabe_MacheDasFormularUngespeichert_UndAenderungenVergessenSetztEsZurueck()
    {
        var formular = KoSpiel(VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "2";
        formular.IsDirty.Should().BeTrue();

        formular.AenderungenVergessen();
        formular.IsDirty.Should().BeFalse();
    }
}
