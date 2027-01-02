using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Tabelle.EntscheidungsspielTestdaten;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>#484 K7: welches angesetzte Entscheidungsspiel bleibt. Soll: Team 1 gegen Team 2 um Platz 1.</summary>
public class EntscheidungsspielAbgleichTests
{
    private static EntscheidungsspielAenderung Abgleich(EntscheidungsspielFormat format, params Spiel[] vorhandene)
    {
        var rahmen = new Entscheidungsspielrahmen([], LigaOhneUebergang: true,
            [new Entscheidungsspielregel { Anlass = EntscheidungsspielAnlass.Titel, Format = format }]);
        Spiel[] spiele = [.. ZweiGleichstaende(), .. vorhandene];
        var tabelle = TabellenRechner.TabelleBerechnen(spiele, LigaRegeln(rahmen));
        var stand = new EntscheidungsspielStand(
            null, tabelle, rahmen.Grenzen(null, tabelle.Count), EntscheidungsspielTrennung.Paarungen(spiele), true);
        return EntscheidungsspielAbgleich.Ermitteln([stand], vorhandene);
    }

    private static Spiel Angesetzt(int heim, int auswaerts, int platz = 1)
    {
        var spiel = Entscheidungsspiel(platz, heim, auswaerts);
        spiel.NeutralerSpielort = new Entscheidungsspielregel().Spielort == EntscheidungsspielOrt.Neutral;
        return spiel;
    }

    private static Spiel Hinspiel(int heim, int auswaerts)
    {
        var spiel = Angesetzt(heim, auswaerts);
        spiel.IstEntscheidungsHinspiel = true;
        return spiel;
    }

    private static void WirdErsetzt(Spiel vorhanden)
    {
        var aenderung = Abgleich(EntscheidungsspielFormat.Einzelspiel, vorhanden);

        aenderung.Entfernen.Should().ContainSingle().Which.Should().BeSameAs(vorhanden);
        aenderung.Anlegen.Should().ContainSingle();
    }

    [Fact]
    public void PassendesSpiel_Bleibt() =>
        Abgleich(EntscheidungsspielFormat.Einzelspiel, Angesetzt(1, 2)).IstLeer.Should().BeTrue();

    [Fact]
    public void PassendesHinUndRueckspiel_Bleibt() =>
        Abgleich(EntscheidungsspielFormat.HinUndRueckspiel, Hinspiel(2, 1), Angesetzt(1, 2)).IstLeer.Should().BeTrue();

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 2)]
    [InlineData(3, 1)]
    [InlineData(2, 3)]
    public void FremdePaarung_WirdErsetzt(int heim, int auswaerts) => WirdErsetzt(Angesetzt(heim, auswaerts));

    [Fact]
    public void SpielUmEinenAnderenPlatz_WirdErsetzt() => WirdErsetzt(Angesetzt(1, 2, platz: 3));

    [Fact]
    public void GetauschtesHeimrechtOhneErgebnis_WirdErsetzt() => WirdErsetzt(Angesetzt(2, 1));

    [Fact]
    public void AndereRemisRegelOhneErgebnis_WirdErsetzt()
    {
        var spiel = Angesetzt(1, 2);
        spiel.EntscheidungsRemisErlaubt = true;

        WirdErsetzt(spiel);
    }
}
