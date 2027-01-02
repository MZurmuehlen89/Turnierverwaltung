using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Tabelle.EntscheidungsspielTestdaten;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>#484 K13: die Sätze unter der Tabelle. Teams 1 und 2 liegen gleichauf vorn.</summary>
public class EntscheidungsspielHinweiseTests
{
    private static string Satz(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort, params Spiel[] entscheidung)
    {
        var rahmen = new Entscheidungsspielrahmen([], LigaOhneUebergang: true,
            [new Entscheidungsspielregel { Anlass = EntscheidungsspielAnlass.Titel, Format = format, Spielort = ort }]);
        Spiel[] spiele = [.. ZweiGleichstaende(), .. entscheidung];
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, LigaRegeln(rahmen));
        var stand = new EntscheidungsspielStand(
            null, tabelle, rahmen.Grenzen(null, tabelle.Count), EntscheidungsspielTrennung.Paarungen(spiele), true);
        return EntscheidungsspielHinweise.Fuer(stand, spiele).Should().ContainSingle().Subject.Text;
    }

    private static string Einzelspiel(Spiel entscheidung) =>
        Satz(EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.Neutral, entscheidung);

    [Theory]
    [InlineData(EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.Neutral, "auf neutralem Platz")]
    [InlineData(EntscheidungsspielFormat.Einzelspiel, EntscheidungsspielOrt.BesserPlatzierter, "in einem Spiel bei Team 1")]
    [InlineData(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter, "in Hin- und Rückspiel")]
    public void Offen_NenntWerWieUmWelchenPlatzSpielt(
        EntscheidungsspielFormat format, EntscheidungsspielOrt ort, string wie)
    {
        Satz(format, ort).Should().Be($"Platz 1 und 2 sind offen: Team 1 und Team 2 spielen {wie} um Platz 1.");
    }

    [Fact]
    public void RegulaerGewonnen_NenntDenSiegerZuerst()
    {
        Einzelspiel(Entscheidungsspiel(1, 1, 2, 0, 1))
            .Should().Be("Entscheidungsspiel um Platz 1: Team 2 gewinnt 1:0 gegen Team 1.");
    }

    [Fact]
    public void NachVerlaengerung_NenntDenStandNach90Minuten()
    {
        var spiel = Entscheidungsspiel(1, 1, 2, 1, 1);
        spiel.Ergebnis!.HeimToreVerlaengerung = 1;
        spiel.Ergebnis.AuswaertsToreVerlaengerung = 0;
        spiel.Ergebnis.EntscheidungArt = EntscheidungArt.Verlaengerung;
        spiel.Ergebnis.SiegerMannschaftId = 1;

        Einzelspiel(spiel).Should().Be("Entscheidungsspiel um Platz 1: Team 1 gewinnt 2:1 (1:1) n.V. gegen Team 2.");
    }

    [Fact]
    public void NachElfmeterschiessen_StehtDerElfmeterstandAusSichtDesSiegersDahinter()
    {
        var spiel = Entscheidungsspiel(1, 1, 2, 1, 1);
        spiel.Ergebnis!.EntscheidungArt = EntscheidungArt.Elfmeterschiessen;
        spiel.Ergebnis.HeimElfmetertore = 4;
        spiel.Ergebnis.AuswaertsElfmetertore = 5;
        spiel.Ergebnis.SiegerMannschaftId = 2;

        Einzelspiel(spiel).Should().Be(
            "Entscheidungsspiel um Platz 1: Team 2 gewinnt gegen Team 1, 1:1, 5:4 im Elfmeterschießen.");
    }

    [Fact]
    public void Remis_VerweistAufDieWeiterenKriterien()
    {
        Einzelspiel(Entscheidungsspiel(1, 1, 2, 1, 1)).Should().Be(
            "Entscheidungsspiel um Platz 1: Team 1 und Team 2 trennen sich 1:1, es entscheiden die weiteren Kriterien.");
    }

    [Fact]
    public void HinUndRueckspiel_NenntDasGesamtergebnis()
    {
        var hin = Entscheidungsspiel(1, 2, 1, 0, 2);
        hin.IstEntscheidungsHinspiel = true;
        var rueck = Entscheidungsspiel(1, 1, 2, 0, 1);
        rueck.IstRueckspiel = true;
        rueck.Ergebnis!.SiegerMannschaftId = 1;

        Satz(EntscheidungsspielFormat.HinUndRueckspiel, EntscheidungsspielOrt.BesserPlatzierter, rueck, hin)
            .Should().Be("Entscheidungsspiel um Platz 1: Team 1 gewinnt gegen Team 2, gesamt 2:1.");
    }
}
