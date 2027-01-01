using FluentAssertions;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Fussballturnierverwaltung.Tests.Architektur;

/// <summary>#843 K10: ViewModels und Web-Komponenten lesen keinen Ausnahmetext selbst, sondern über
/// <c>Fehlertext</c>; sonst stünden Pfade oder Serveradressen auf einem fremden Handy.</summary>
public partial class FehlertextWaechterTests
{
    // Läuft nur im Startfenster von WinUI bzw. wertet den Text nur aus, zeigt ihn also nie im Netz
    private static readonly string[] Ausgenommen = ["EinrichtungViewModel.cs", "DbContextReentrancySchutz.cs"];

    [GeneratedRegex(@"\.Message\b|GetBaseException\(")]
    private static partial Regex AusnahmetextRegex();

    private static IEnumerable<string> Quelldateien()
    {
        var src = Path.Combine(
            typeof(FehlertextWaechterTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "RepoWurzel").Value!,
            "src");
        string[] ordner =
        [
            Path.Combine(src, "Fussballturnierverwaltung.Praesentation"),
            Path.Combine(src, "Fussballturnierverwaltung.Web", "Components")
        ];
        var trenner = Path.DirectorySeparatorChar;
        return ordner.SelectMany(o => Directory.EnumerateFiles(o, "*.*", SearchOption.AllDirectories))
            .Where(datei => Path.GetExtension(datei) is ".cs" or ".razor")
            .Where(datei => !datei.Contains($"{trenner}obj{trenner}") && !datei.Contains($"{trenner}bin{trenner}"));
    }

    [Fact]
    public void KeineOberflaeche_LiestDenAusnahmetextSelbst()
    {
        var fundstellen = Quelldateien()
            .Where(datei => !Ausgenommen.Contains(Path.GetFileName(datei)))
            .Where(datei => AusnahmetextRegex().IsMatch(File.ReadAllText(datei)))
            .Select(Path.GetFileName)
            .ToList();

        fundstellen.Should().BeEmpty("Ausnahmen gehen über Fehlertext.Fuer bzw. BereitsProtokolliert auf den Bildschirm");
    }
}
