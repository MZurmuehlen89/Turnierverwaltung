using System.Reflection;
using System.Xml.Linq;
using FluentAssertions;
using static Fussballturnierverwaltung.Tests.Architektur.Schichten;
using NetArchTest.Rules;

namespace Fussballturnierverwaltung.Tests.Architektur;

/// <summary>Abhängigkeitsrichtung Domain ← Application ← Praesentation ← WinUi/Web, Infrastructure daneben (Root-CLAUDE.md, #540, #610, #794).</summary>
public class SchichtabhaengigkeitenTests
{
    private const string EF_CORE = "Microsoft.EntityFrameworkCore";

    [Fact]
    public void Domain_HaengtVonKeinerAnderenSchichtUndKeinemFrameworkAb()
    {
        Types.InAssembly(DomainAssembly)
            .Should().NotHaveDependencyOnAny(APPLICATION, INFRASTRUCTURE, PRAESENTATION, WINUI, WEB, EF_CORE, "Microsoft.Extensions")
            .SollteErfuelltSein();
    }

    [Fact]
    public void Application_HaengtNichtVonInfrastructureWinUiOderEfCoreAb()
    {
        // EF Core bleibt in Infrastructure: Application kennt nur die Repository-Interfaces (Bestandsaufnahme #540)
        Types.InAssembly(ApplicationAssembly)
            .Should().NotHaveDependencyOnAny(INFRASTRUCTURE, PRAESENTATION, WINUI, WEB, EF_CORE)
            .SollteErfuelltSein();
    }

    [Fact]
    public void Infrastructure_HaengtNichtVonPraesentationUndWinUiAb()
    {
        Types.InAssembly(InfrastructureAssembly)
            .Should().NotHaveDependencyOnAny(PRAESENTATION, WINUI, WEB)
            .SollteErfuelltSein();
    }

    // ── Praesentation: die ViewModel-Schicht ohne Windows und ohne Infrastructure (#610) ───────────────────────────

    [Fact]
    public void Praesentation_HaengtNichtVonInfrastructureWinUiOderWindowsAb()
    {
        // Ohne diese Grenze liefe die Bibliothek nicht auf den Linux-Runnern und nicht im Web (#611)
        Types.InAssembly(PraesentationAssembly)
            .Should().NotHaveDependencyOnAny(INFRASTRUCTURE, WINUI, WEB, "Microsoft.UI", "Microsoft.Windows", "Windows", "WinRT", EF_CORE)
            .SollteErfuelltSein();
    }

    [Fact]
    public void Praesentation_VerweistVonDenEigenenProjektenNurAufDomainUndApplication()
    {
        var verweise = Projektdatei().Descendants("ProjectReference")
            .Select(v => Path.GetFileNameWithoutExtension(((string?)v.Attribute("Include") ?? "").Replace('\\', '/')))
            .ToList();

        verweise.Should().BeEquivalentTo([DOMAIN, APPLICATION]);
    }

    [Fact]
    public void Praesentation_ZieltAufNet10OhneWindowsZusatz()
    {
        Projektdatei().Descendants("TargetFramework").Select(t => t.Value).Should().ContainSingle().Which.Should().Be("net10.0");
    }

    // ── Web: die zweite Oberfläche neben WinUi (#794) ──────────────────────────────────────────────────────────────

    [Fact]
    public void Web_HaengtNichtVonWinUiOderWindowsAb()
    {
        // Der Web-Server läuft eigenständig (Hosting-Variante 2, #611) und auf Linux-Runnern (#796)
        Types.InAssembly(Schichten.WebAssembly) // qualifiziert: bUnit bringt einen Namensraum WebAssembly mit
            .Should().NotHaveDependencyOnAny(WINUI, "Microsoft.UI", "Microsoft.Windows", "Windows", "WinRT")
            .SollteErfuelltSein();
    }

    // Aus der Projektdatei statt aus den Metadaten der Assembly: ein ungenutzter Verweis steht nicht in der Assembly
    private static XDocument Projektdatei()
    {
        var wurzel = typeof(SchichtabhaengigkeitenTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "RepoWurzel").Value!;
        return XDocument.Load(Path.Combine(wurzel, "src", PRAESENTATION, PRAESENTATION + ".csproj"));
    }
}
