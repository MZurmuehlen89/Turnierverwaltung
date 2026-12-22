using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Was der kompakte Zeitstrahl aus den Zeilen der Zeitleiste zeigt (#805), für WinUI und Web.</summary>
public class ZeitstrahlBildTests
{
    [Fact]
    public void Marker_OhneTrennerElfmeterschuesseUndTaktikwechsel()
    {
        var bild = ZeitstrahlBild.Aus(
        [
            EinzelspielEreignisZeile.Trenner("ANPFIFF", TrennerArt.Start),
            Zeile("Tor", minute: 10) with { IstTor = true },
            Zeile("Gelbe Karte", minute: 20) with { IstGelbeKarte = true },
            Zeile("Taktikwechsel", minute: 30) with { IstTaktikwechsel = true },
            Zeile("Rote Karte", minute: 50) with { IstRoteKarte = true },
            Zeile("Großchance", minute: 60) with { IstGrosschance = true },
            Zeile("Elfmeter verwandelt", minute: 121) with { IstElfmeterschuss = true, IstTor = true }
        ]);

        bild.Marker.Select(m => m.Zeile.Art).Should().Equal("Tor", "Gelbe Karte", "Rote Karte", "Großchance");
    }

    [Theory]
    [InlineData(null, "90+4' Tor – Nordheim")]
    [InlineData("per Kopfball", "90+4' Tor per Kopfball – Nordheim")]
    public void Beschreibung_NenntMinuteArtDetailUndMannschaft(string? detail, string erwartet)
    {
        var zeile = new EinzelspielEreignisZeile("90+4'", "Nordheim", "Tor", IstHeimSeite: true, Detail: detail, MinuteWert: 90);

        ZeitstrahlBild.Aus([zeile]).Marker.Single().Beschreibung.Should().Be(erwartet);
    }

    [Theory]
    [InlineData(45, false)]
    [InlineData(90, false)]
    [InlineData(105, true)]
    [InlineData(120, true)]
    public void MitVerlaengerung_ErstAbEinemTrennerNachDer90(int minute, bool erwartet) =>
        ZeitstrahlBild.Aus([EinzelspielEreignisZeile.Trenner("Abschnitt", minuteWert: minute)])
            .MitVerlaengerung.Should().Be(erwartet);

    [Fact]
    public void MitVerlaengerung_AuchOhneEreignisInDerVerlaengerung()
    {
        var ergebnis = new SimulationsErgebnis(1, 1, 0, 0, 5, 4, EntscheidungArt.Elfmeterschiessen, []);
        var zeilen = Zeitleiste.Erstellen(
            ergebnis, [new ZeitleistenEreignis(12, null, EreignisArt.Tor, true, "Tor", false)],
            new SpielSeite(null, "Heim"), new SpielSeite(null, "Gast"));

        ZeitstrahlBild.Aus(zeilen).MitVerlaengerung.Should().BeTrue();
    }

    [Fact]
    public void Elfmeter_JeSeiteInDerReihenfolgeDerSchuesse()
    {
        var bild = ZeitstrahlBild.Aus(
        [
            Schuss(minute: 123, heim: true, verwandelt: false),
            Schuss(minute: 121, heim: true, verwandelt: true),
            Schuss(minute: 122, heim: false, verwandelt: true)
        ]);

        bild.HeimElfmeter.Should().Equal(true, false);
        bild.AuswaertsElfmeter.Should().Equal(true);
        bild.HatElfmeter.Should().BeTrue();
    }

    [Fact]
    public void OhneZeilen_NichtsZuZeigen()
    {
        var bild = ZeitstrahlBild.Aus([]);

        bild.Marker.Should().BeEmpty();
        bild.HatElfmeter.Should().BeFalse();
        bild.MitVerlaengerung.Should().BeFalse();
    }

    private static EinzelspielEreignisZeile Zeile(string art, int minute, bool heim = true) =>
        new($"{minute}'", heim ? "Heim" : "Gast", art, heim, MinuteWert: minute);

    private static EinzelspielEreignisZeile Schuss(int minute, bool heim, bool verwandelt) =>
        Zeile(verwandelt ? "Elfmeter verwandelt" : "Elfmeter verschossen", minute, heim) with
        {
            IstElfmeterschuss = true,
            IstTor = verwandelt,
            IstElfmeterVerschossen = !verwandelt
        };
}
