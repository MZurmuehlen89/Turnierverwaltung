using FluentAssertions;
using Fussballturnierverwaltung.Infrastructure.Webzugang;

namespace Fussballturnierverwaltung.Tests.Webzugang;

public sealed class EntwicklungsWebProgrammTests : IDisposable
{
    private readonly string _bin = Path.Combine(Path.GetTempPath(), $"tv bin {Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_bin)) Directory.Delete(_bin, recursive: true);
    }

    [Fact]
    public void Neuestes_NimmtDenZuletztGebautenDebugStand()
    {
        var neu = Anlegen(2, "x64", "Debug", "net10.0");
        Anlegen(1, "Debug", "net10.0");
        Anlegen(3, "Release", "net10.0");
        Anlegen(4, "Debug", "net10.0", "publish");

        EntwicklungsWebProgramm.Neuestes(_bin).Should().Be(neu);
    }

    [Fact]
    public void Neuestes_ZaehltAuchEineNeuereBibliothekNebenDerUnveraendertenWebDll()
    {
        var neu = Anlegen(1, "Debug", "net10.0");
        Anlegen(2, "x64", "Debug", "net10.0");
        Bibliothek(Path.Combine(Path.GetDirectoryName(neu)!, "Fussballturnierverwaltung.Infrastructure.dll"), 3);

        EntwicklungsWebProgramm.Neuestes(_bin).Should().Be(neu);
    }

    [Fact]
    public void Neuestes_OhneBau_IstLeer() => EntwicklungsWebProgramm.Neuestes(_bin).Should().BeNull();

    private string Anlegen(int tag, params string[] teile)
    {
        var ordner = Directory.CreateDirectory(Path.Combine([_bin, .. teile])).FullName;
        var programm = Path.Combine(ordner, WebServerProzess.PROGRAMMNAME);
        File.WriteAllText(programm, "");
        Bibliothek(Path.ChangeExtension(programm, ".dll"), tag);
        return programm;
    }

    private static void Bibliothek(string pfad, int tag)
    {
        File.WriteAllText(pfad, "");
        File.SetLastWriteTimeUtc(pfad, new DateTime(2026, 1, tag, 0, 0, 0, DateTimeKind.Utc));
    }
}
