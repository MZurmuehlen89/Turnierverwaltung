using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Application.Stammdaten;

/// <summary>Suche in einer Auswahl beim Tippen (#479, #729): Name oder ein weiterer Suchtext enthält die Eingabe, ohne
/// Groß-/Kleinschreibung; Treffer am Namensanfang stehen vorn, sonst bleibt die gelieferte Reihenfolge.</summary>
public static class MannschaftsSuche
{
    public static IReadOnlyList<Mannschaft> Treffer(IEnumerable<Mannschaft> mannschaften, string? eingabe) =>
        Treffer(mannschaften, eingabe, m => m.Name, m => [m.Kurzname]);

    /// <summary>Länder: Name, Kurzname oder FIFA-Code (#729).</summary>
    public static IReadOnlyList<Land> Treffer(IEnumerable<Land> laender, string? eingabe) =>
        Treffer(laender, eingabe, l => l.Name, l => [l.Kurzname, l.FifaCode]);

    public static IReadOnlyList<T> Treffer<T>(
        IEnumerable<T> elemente, string? eingabe, Func<T, string> name, Func<T, IEnumerable<string>> weitereTexte)
    {
        var text = eingabe?.Trim() ?? "";
        if (text.Length == 0) return [.. elemente];

        return
        [
            .. elemente
                .Where(e => Enthaelt(name(e), text) || weitereTexte(e).Any(t => Enthaelt(t, text)))
                .OrderBy(e => name(e).StartsWith(text, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
        ];
    }

    private static bool Enthaelt(string wert, string text) =>
        wert.Contains(text, StringComparison.CurrentCultureIgnoreCase);
}
