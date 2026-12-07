namespace Fussballturnierverwaltung.Application.Zufall;

/// <summary>
/// Einzige Quelle für Zufall in Auslosung, Spielplan und Simulation (#519). Ohne festen Seed ist jeder Vorgang
/// zufällig wie bisher. Mit festem Seed (Konfiguration <c>Zufall:Seed</c>, für GUI-Tests, #494) beginnt jeder
/// Vorgang mit derselben Zufallsfolge, damit sich ein fehlgeschlagener Lauf reproduzieren lässt. Die Seed-Folge
/// (<see cref="Folge"/>) ist für Unit-Tests: jeder Vorgang anders, jeder Lauf gleich (#755).
/// Jeder Vorgang bekommt ein eigenes <see cref="Random"/>: so teilen sich keine zwei Threads eine Instanz.
/// </summary>
public sealed class Zufallsquelle
{
    private readonly int? _festerSeed;
    private readonly Random? _seedFolge;

    public Zufallsquelle(int? festerSeed = null) => _festerSeed = festerSeed;

    private Zufallsquelle(Random seedFolge) => _seedFolge = seedFolge;

    /// <summary>
    /// Jeder Vorgang bekommt einen anderen Seed, die Seeds folgen aber fest aus <paramref name="startwert"/>.
    /// Für Unit-Tests, die über Wiederholungen verschiedene Ziehungen brauchen und trotzdem in jedem Lauf gleich
    /// ziehen sollen (#755: ungesäter Zufall machte Ausgang und Abdeckung im Mutationslauf vom Lauf abhängig).
    /// </summary>
    public static Zufallsquelle Folge(int startwert) => new(new Random(startwert));

    public int? FesterSeed => _festerSeed;

    public int SeedZiehen()
    {
        if (_festerSeed is { } seed) return seed;
        if (_seedFolge is null) return Random.Shared.Next();
        lock (_seedFolge) return _seedFolge.Next();
    }

    public Random Erzeugen() => new(SeedZiehen());
}
