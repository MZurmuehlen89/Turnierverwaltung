using Fussballturnierverwaltung.Application.Zufall;

namespace Fussballturnierverwaltung.Tests.Zufall;

/// <summary>
/// Zufallsquelle der Unit-Tests: jeder Testlauf zieht gleich, jeder Vorgang aber anders (#755). Ungesäter Zufall
/// machte Ausgang und Abdeckung eines Tests vom Lauf abhängig; im Mutationslauf wechselte derselbe Mutant dadurch
/// zwischen erkannt, überlebt und ohne Abdeckung.
/// </summary>
internal static class TestZufall
{
    private const int STARTWERT = 755;

    public static Zufallsquelle Folge() => Zufallsquelle.Folge(STARTWERT);
}
