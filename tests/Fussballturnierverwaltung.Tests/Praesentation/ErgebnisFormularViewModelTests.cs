using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Die Ergebnisleiste des Spielplans (#391, #402): wann „Speichern“ möglich ist und welche Zeilen sie zeigt
/// (Verlängerung, Silver-Goal-Haken, Elfmeterschießen, Los). Seit #782 prüfen das diese Tests; die GUI-Szenarien
/// (Ergebnisleiste, Wiederholungsspiel) behalten Bindung, Speichern und die Kürzel in der Spielliste (deren Texte
/// prüft <c>SpielErgebnisFormatiererTests</c>).</summary>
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

    [Theory]
    [InlineData("199", true)]
    [InlineData("200", false)]
    [InlineData("3000000000", false)] // passt nicht in int und würde sonst als 0 gespeichert
    public void Tore_HabenEineObergrenze(string tore, bool erlaubt) // #862
    {
        var formular = KoSpiel(VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = tore;
        formular.AuswaertsToreRegulaer = "1";

        formular.KannSpeichern.Should().Be(erlaubt);
        (formular.EingabeFehler is null).Should().Be(erlaubt);
    }

    [Fact]
    public void Elfmetertore_UeberDerGrenze_SperrenDasSpeichern() // #862
    {
        var formular = KoSpiel(VerfahrenArt.Elfmeterschiessen);
        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";

        var gemeldet = new List<string?>();
        formular.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);

        formular.HeimElfmetertore = "200";

        gemeldet.Should().Contain([nameof(formular.EingabeFehler), nameof(formular.KannSpeichern)]);
        formular.KannSpeichern.Should().BeFalse();
        formular.EingabeFehler.Should().Contain("199");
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

    [Fact]
    public void Verlaengerungszeile_ErscheintNurBeiRemisNach90Minuten()
    {
        var formular = KoSpiel(VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "2";
        formular.AuswaertsToreRegulaer = "1";
        formular.VerlaengerungAktiv.Should().BeFalse("ohne Remis bleibt nur die 90-Minuten-Zeile");

        formular.AuswaertsToreRegulaer = "2";
        formular.VerlaengerungAktiv.Should().BeTrue();
    }

    [Fact]
    public void SilverGoalHaken_NurNachSiegInDerVerlaengerung_UndEntscheidetZwischenSilverGoalUndVerlaengerung()
    {
        var formular = KoSpiel(VerfahrenArt.SilverGoal, VerfahrenArt.Elfmeterschiessen);
        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";
        formular.SilverGoalWaehlbar.Should().BeFalse("vor einem Sieg in der Verlängerung gibt es keinen Haken");

        formular.HeimToreVerlaengerung = "1";
        formular.AuswaertsToreVerlaengerung = "1";
        formular.SilverGoalWaehlbar.Should().BeFalse("ein Remis in der Verlängerung entscheidet nichts");

        formular.HeimToreVerlaengerung = "2";
        formular.SilverGoalWaehlbar.Should().BeTrue();
        formular.AlsEingabe().EntscheidungArt.Should().Be(EntscheidungArt.Verlaengerung, "ohne Haken gilt n.V. nach 120 Minuten");

        formular.SilverGoalNachErsterHaelfte = true;
        formular.AlsEingabe().EntscheidungArt.Should().Be(EntscheidungArt.SilverGoal, "mit Haken gilt Silver Goal");
    }

    [Fact]
    public void SilverGoalHaken_GibtEsNurUnterSilverGoal()
    {
        var formular = KoSpiel(VerfahrenArt.GoldenGoal, VerfahrenArt.Elfmeterschiessen);

        formular.HeimToreRegulaer = "1";
        formular.AuswaertsToreRegulaer = "1";
        formular.HeimToreVerlaengerung = "2";
        formular.AuswaertsToreVerlaengerung = "1";

        formular.SilverGoalWaehlbar.Should().BeFalse("unter Golden Goal gibt es keinen Haken");
        formular.AlsEingabe().EntscheidungArt.Should().Be(EntscheidungArt.GoldenGoal);
    }

    [Fact]
    public void Elfmeterzeile_FolgtDerTorlosenVerlaengerung_OderDemRemisOhneVerlaengerung()
    {
        var mitVerlaengerung = KoSpiel(VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);
        mitVerlaengerung.HeimToreRegulaer = "1";
        mitVerlaengerung.AuswaertsToreRegulaer = "1";
        mitVerlaengerung.ElfmeterAktiv.Should().BeFalse("erst entscheidet die Verlängerung");

        mitVerlaengerung.HeimToreVerlaengerung = "1";
        mitVerlaengerung.AuswaertsToreVerlaengerung = "1";
        mitVerlaengerung.HeimElfmetertore = "4";
        mitVerlaengerung.AuswaertsElfmetertore = "3";

        mitVerlaengerung.ElfmeterAktiv.Should().BeTrue();
        var eingabe = mitVerlaengerung.AlsEingabe();
        eingabe.EntscheidungArt.Should().Be(EntscheidungArt.Elfmeterschiessen);
        (eingabe.HeimElfmetertore, eingabe.AuswaertsElfmetertore).Should().Be((4, 3));

        var ohneVerlaengerung = KoSpiel(VerfahrenArt.Elfmeterschiessen);
        ohneVerlaengerung.HeimToreRegulaer = "1";
        ohneVerlaengerung.AuswaertsToreRegulaer = "1";
        ohneVerlaengerung.VerlaengerungAktiv.Should().BeFalse();
        ohneVerlaengerung.ElfmeterAktiv.Should().BeTrue("ohne Verlängerung folgt das Elfmeterschießen direkt");
    }

    [Fact]
    public void LosZeile_ErsetztDasElfmeterschiessen_UndSperrtSpeichernBisZumLosgewinner()
    {
        var formular = KoSpiel(VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Losentscheid);
        formular.HeimToreRegulaer = "0";
        formular.AuswaertsToreRegulaer = "0";
        formular.HeimToreVerlaengerung = "0";
        formular.AuswaertsToreVerlaengerung = "0";

        formular.LosAktiv.Should().BeTrue();
        formular.ElfmeterAktiv.Should().BeFalse("das Regelwerk kennt kein Elfmeterschießen");
        formular.KannSpeichern.Should().BeFalse("ohne Losgewinner ist Speichern gesperrt");

        formular.LosFuerAuswaerts = true;

        formular.KannSpeichern.Should().BeTrue();
        var eingabe = formular.AlsEingabe();
        eingabe.EntscheidungArt.Should().Be(EntscheidungArt.Losentscheid);
        eingabe.LosGewinnerHeim.Should().BeFalse("das Los fiel auf das Auswärtsteam");
    }

    [Fact]
    public void GespeichertesSilverGoal_OeffnetMitGesetztemHaken()
    {
        var formular = FormularMitErgebnis(
            [VerfahrenArt.SilverGoal],
            new SpielErgebnis
            {
                HeimToreRegulaer = 1, AuswaertsToreRegulaer = 1, HeimToreVerlaengerung = 1, AuswaertsToreVerlaengerung = 0,
                EntscheidungArt = EntscheidungArt.SilverGoal, SiegerMannschaftId = 10
            });

        formular.SilverGoalNachErsterHaelfte.Should().BeTrue();
        formular.SilverGoalWaehlbar.Should().BeTrue();
        formular.IsDirty.Should().BeFalse("das Öffnen ist keine Änderung");
    }

    [Fact]
    public void GespeicherterLosentscheid_OeffnetMitGewaehltemGewinner()
    {
        var formular = FormularMitErgebnis(
            [VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Losentscheid],
            new SpielErgebnis
            {
                HeimToreRegulaer = 0, AuswaertsToreRegulaer = 0, HeimToreVerlaengerung = 0, AuswaertsToreVerlaengerung = 0,
                EntscheidungArt = EntscheidungArt.Losentscheid, SiegerMannschaftId = 20
            });

        formular.LosAktiv.Should().BeTrue();
        formular.LosFuerAuswaerts.Should().BeTrue("der gespeicherte Sieger ist das Auswärtsteam");
        formular.LosFuerHeim.Should().BeFalse();
    }

    private static ErgebnisFormularViewModel FormularMitErgebnis(VerfahrenArt[] verfahren, SpielErgebnis ergebnis)
    {
        var runde = new TurnierRunde { Id = 1, Rundenart = Rundenart.KoRunde };
        var spiel = new Spiel
        {
            Id = 1, Spielnummer = 1, TurnierRundeId = 1, HeimMannschaftId = 10, AuswaertsMannschaftId = 20, Ergebnis = ergebnis
        };
        var formular = new ErgebnisFormularViewModel();
        formular.ErlaubteVerfahrenSetzen(verfahren);
        formular.AusFuellenMit(spiel, runde, [runde], "", hinspielTore: null);
        return formular;
    }
}
