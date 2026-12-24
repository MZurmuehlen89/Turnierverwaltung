using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Tests.Praesentation;

public class ThemeServiceTests
{
    [Theory]
    [InlineData(ThemeModus.Hell)]
    [InlineData(ThemeModus.Dunkel)]
    public void Konstruktor_LaedtDenGespeichertenModus(ThemeModus gespeichert)
    {
        var service = new ThemeService(new TestSpeicher(gespeichert));

        service.AktuellerModus.Should().Be(gespeichert);
    }

    [Theory]
    [InlineData(ThemeModus.Hell, ThemeModus.Dunkel)]
    [InlineData(ThemeModus.Dunkel, ThemeModus.Hell)]
    public void Umschalten_WechseltMeldetUndSpeichert(ThemeModus vorher, ThemeModus nachher)
    {
        var speicher = new TestSpeicher(vorher);
        var service = new ThemeService(speicher);
        var gemeldet = new List<ThemeModus>();
        service.ModusGeaendert += gemeldet.Add;

        service.Umschalten();

        service.AktuellerModus.Should().Be(nachher);
        gemeldet.Should().Equal(nachher);
        speicher.Gespeichert.Should().Equal(nachher);
    }

    private sealed class TestSpeicher(ThemeModus modus) : IThemeSpeicher
    {
        public List<ThemeModus> Gespeichert { get; } = [];

        public ThemeModus Laden() => modus;

        public void Speichern(ThemeModus neuerModus) => Gespeichert.Add(neuerModus);
    }
}
