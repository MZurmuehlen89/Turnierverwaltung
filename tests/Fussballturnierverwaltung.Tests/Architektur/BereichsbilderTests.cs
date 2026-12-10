using FluentAssertions;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Fussballturnierverwaltung.Tests.Architektur;

/// <summary>Bereichsbilder (#269, #728): Zu jedem Bildnamen in den ViewModels gibt es genau eine Datei unter
/// <c>Assets/Bereiche</c>, und jede Datei wird verwendet. Das Testprojekt referenziert <c>WinUi</c> nicht, deshalb
/// liest der Test die Quelldateien (Repo-Wurzel aus den Bau-Metadaten). Ein Tippfehler im Namen zeigt zur Laufzeit nur
/// ein leeres Panel.</summary>
public partial class BereichsbilderTests
{
    [GeneratedRegex("\"(bereich-[a-z0-9-]+)\"")]
    private static partial Regex BildnameRegex();

    // Beim Bauen festgehalten (AssemblyMetadata im csproj), nicht aus dem Quellpfad abgeleitet
    private static string ProjektOrdner(string projekt) =>
        Path.Combine(
            typeof(BereichsbilderTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "RepoWurzel").Value!,
            "src", projekt);

    private static string WinUiOrdner() => ProjektOrdner("Fussballturnierverwaltung.WinUi");

    // Die ViewModels liegen seit #610 in Praesentation; vier bleiben in WinUi (Datenbankwartung, Ladeanzeige)
    private static SortedSet<string> VerwendeteNamen() =>
        [.. new[] { ProjektOrdner("Fussballturnierverwaltung.Praesentation"), WinUiOrdner() }
            .SelectMany(ordner => Directory.EnumerateFiles(Path.Combine(ordner, "ViewModels"), "*.cs"))
            .SelectMany(datei => BildnameRegex().Matches(File.ReadAllText(datei)).Select(m => m.Groups[1].Value))];

    private static SortedSet<string> VorhandeneDateien() =>
        [.. Directory.EnumerateFiles(Path.Combine(WinUiOrdner(), "Assets", "Bereiche"), "*.jpg")
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()];

    [Fact]
    public void JederVerwendeteBildname_HatEineDatei()
    {
        var fehlend = VerwendeteNamen().Except(VorhandeneDateien(), StringComparer.Ordinal).ToList();

        fehlend.Should().BeEmpty("zu diesen Namen fehlt die Datei in Assets/Bereiche (Schreibweise genau, Linux unterscheidet Groß-/Kleinschreibung)");
    }

    [Fact]
    public void JedeBilddatei_WirdVerwendet()
    {
        var unbenutzt = VorhandeneDateien().Except(VerwendeteNamen(), StringComparer.Ordinal).ToList();

        unbenutzt.Should().BeEmpty("diese Dateien in Assets/Bereiche nennt kein ViewModel");
    }

    [Fact]
    public void Quellen_WerdenGefunden()
    {
        VerwendeteNamen().Should().NotBeEmpty();
        VorhandeneDateien().Should().NotBeEmpty();
    }
}
