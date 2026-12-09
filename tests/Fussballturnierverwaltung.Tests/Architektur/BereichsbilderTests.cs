using FluentAssertions;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Fussballturnierverwaltung.Tests.Architektur;

/// <summary>Bereichsbilder (#269, #728): Zu jedem Bildnamen in den ViewModels gibt es genau eine Datei unter
/// <c>Assets/Bereiche</c>, und jede Datei wird verwendet. Das Testprojekt referenziert <c>WinUi</c> nicht, deshalb
/// liest der Test die Quelldateien (Pfad über den Ort dieser Datei). Ein Tippfehler im Namen zeigt zur Laufzeit nur
/// ein leeres Panel.</summary>
public partial class BereichsbilderTests
{
    [GeneratedRegex("\"(bereich-[a-z0-9-]+)\"")]
    private static partial Regex BildnameRegex();

    private static string WinUiOrdner([CallerFilePath] string dieseDatei = "")
    {
        // …/tests/Fussballturnierverwaltung.Tests/Architektur/BereichsbilderTests.cs → Repo-Wurzel drei Ebenen höher
        var wurzel = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(dieseDatei)!, "..", "..", ".."));
        return Path.Combine(wurzel, "src", "Fussballturnierverwaltung.WinUi");
    }

    private static SortedSet<string> VerwendeteNamen() =>
        [.. Directory.EnumerateFiles(Path.Combine(WinUiOrdner(), "ViewModels"), "*.cs")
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
