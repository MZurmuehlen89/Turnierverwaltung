namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Worauf eine Aktion an einem Element einer Liste mit Mehrfachmarkierung wirkt (Windows-Explorer-Konvention,
/// #300): ist es markiert, auf alle markierten — sonst nur auf dieses eine.</summary>
public static class MarkierAuswahl
{
    public static List<T> Ziel<T>(IReadOnlyCollection<T> markiert, T angeklickt) where T : notnull =>
        markiert.Contains(angeklickt) ? [.. markiert] : [angeklickt];
}
