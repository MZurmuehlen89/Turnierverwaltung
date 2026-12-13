using FluentAssertions;

namespace GuiTest.Framework.Tests;

/// <summary>Doppelte Treffer der UIA-Suche (#786): Direkt nach einer ComboBox-Auswahl lieferte
/// <c>FindAllDescendants</c> dieselbe ComboBox (gleiche RuntimeId) zweimal, eine Zählung der Zeilen war damit um eins
/// zu hoch.</summary>
public class SelectionTests
{
    private sealed record Treffer(string Name, int[]? RuntimeId);

    private static IReadOnlyList<string> Namen(params Treffer[] treffer) =>
        [.. Selection.WithoutDuplicates(treffer, t => t.RuntimeId).Select(t => t.Name)];

    [Fact]
    public void WithoutDuplicates_GleicheRuntimeId_ZaehltNurEinmal()
    {
        Namen(new("Spanien", [42, 7, 4, 14363]), new("Spanien doppelt", [42, 7, 4, 14363]), new("leer", [42, 7, 4, 14447]))
            .Should().Equal("Spanien", "leer");
    }

    [Fact]
    public void WithoutDuplicates_VerschiedeneRuntimeIds_BehaeltAlleInDerReihenfolge()
    {
        Namen(new("a", [1, 2]), new("b", [1, 3]), new("c", [2, 2])).Should().Equal("a", "b", "c");
    }

    [Fact]
    public void WithoutDuplicates_OhneLesbareRuntimeId_BleibtErhalten()
    {
        Namen(new("ohne", null), new("auch ohne", null), new("leer", [])).Should().Equal("ohne", "auch ohne", "leer");
    }
}
