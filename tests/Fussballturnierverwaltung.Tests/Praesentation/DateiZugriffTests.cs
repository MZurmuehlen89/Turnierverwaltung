using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Dialoge;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Quelle und Ziel aus einem Pfad (#807, K2/K3): das Dateiverhalten der WinUI.</summary>
public sealed class DateiZugriffTests : IDisposable
{
    private readonly string _ordner = Path.Combine(Path.GetTempPath(), $"dateizugriff-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_ordner)) Directory.Delete(_ordner, recursive: true);
    }

    [Fact]
    public void Quelle_DateiFehlt_MeldetDenPfad()
    {
        string pfad = Path.Combine(_ordner, "fehlt.csv");

        Action oeffnen = () => DateiQuelle.AusPfad(pfad).Oeffnen();

        oeffnen.Should().Throw<FileNotFoundException>().WithMessage($"Datei nicht gefunden: {pfad}");
    }

    [Fact]
    public async Task Ziel_LegtFehlendesVerzeichnisAn_UndErsetztDenInhalt()
    {
        string pfad = Path.Combine(_ordner, "unter", "m.csv");
        var ziel = DateiZiel.AusPfad(pfad);
        await ziel.SchreibenAsync(new MemoryStream([1, 2, 3]));

        await ziel.SchreibenAsync(new MemoryStream([4]));

        ziel.Bezeichnung.Should().Be(pfad);
        using var gelesen = DateiQuelle.AusPfad(pfad).Oeffnen();
        using var puffer = new MemoryStream();
        await gelesen.CopyToAsync(puffer);
        puffer.ToArray().Should().Equal(4);
    }
}
