using System.Collections.Concurrent;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789: Zähler für die Nachweise zu K2/K3 (offene Sitzungen, Seiten-Scopes, Aktivierungen).</summary>
public static class SpikeZaehler
{
    private static int _sitzungen;
    private static int _seitenScopes;
    private static readonly ConcurrentDictionary<string, int> _aktivierungen = new();
    private static readonly ConcurrentDictionary<string, int> _renders = new();

    public static int OffeneSitzungen => _sitzungen;
    public static int OffeneSeitenScopes => _seitenScopes;
    public static IReadOnlyDictionary<string, int> Aktivierungen => _aktivierungen;
    public static IReadOnlyDictionary<string, int> Renders => _renders;

    public static void SitzungOffen() => Interlocked.Increment(ref _sitzungen);
    public static void SitzungZu() => Interlocked.Decrement(ref _sitzungen);
    public static void SeitenScopeAngelegt() => Interlocked.Increment(ref _seitenScopes);
    public static void SeitenScopeFreigegeben() => Interlocked.Decrement(ref _seitenScopes);
    public static void Aktiviert(string sitzung, string seite) => _aktivierungen.AddOrUpdate($"{sitzung} {seite}", 1, (_, n) => n + 1);
    // Frage e): reiht jede neue Sitzung eine Aktion über OberflaechenTakt ein – kommt sie an? (im WinUI-Prozess nicht)
    public static int TaktEingereiht;
    public static int TaktAusgefuehrt;

    public static void Gerendert(string komponente) => _renders.AddOrUpdate(komponente, 1, (_, n) => n + 1);
}
