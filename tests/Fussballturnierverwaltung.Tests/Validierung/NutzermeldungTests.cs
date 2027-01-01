using FluentAssertions;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Validierung;

/// <summary>#843 K10: Nur für den Nutzer geschriebene Texte erreichen die Oberfläche.</summary>
public class NutzermeldungTests
{
    private const string TECHNISCH = "Host=192.168.0.5;Password=geheim";

    public static TheoryData<Exception> Fachlich =>
    [
        new FachlicheException("Regel"),
        new ValidationException(ValidationErgebnis.MitFehlern(["Regel"])),
        new KeinZugriffException("Regel"),
        new DatenbankEinrichtungException("Regel"),
        new WebServerException("Regel")
    ];

    [Theory]
    [MemberData(nameof(Fachlich))]
    public void EigeneMeldung_BleibtErhalten(Exception ausnahme) =>
        Nutzermeldung.Anzeige(ausnahme).Should().Be(ausnahme.Message);

    [Theory]
    [InlineData(typeof(InvalidOperationException), Nutzermeldung.UNERWARTET)]
    [InlineData(typeof(ArgumentException), Nutzermeldung.UNERWARTET)]
    [InlineData(typeof(Exception), Nutzermeldung.UNERWARTET)]
    [InlineData(typeof(FileNotFoundException), Nutzermeldung.DATEI_FEHLT)]
    [InlineData(typeof(IOException), Nutzermeldung.DATEI)]
    [InlineData(typeof(UnauthorizedAccessException), Nutzermeldung.DATEI)]
    public void FremdeMeldung_WirdNieGezeigt(Type typ, string erwartet)
    {
        var ausnahme = (Exception)Activator.CreateInstance(typ, TECHNISCH)!;

        Nutzermeldung.Anzeige(ausnahme).Should().Be(erwartet);
        Nutzermeldung.Aus(ausnahme).Should().BeNull();
    }
}
