namespace Fussballturnierverwaltung.Application.Abstraktionen;

/// <summary>Lässt einen Ablauf aus Lesen und Schreiben je Turnier nur einmal gleichzeitig laufen, auch über Geräte hinweg
/// (#866).</summary>
public interface IAblaufsperre
{
    /// <summary>Wartet, bis die Sperre des Turniers frei ist, und hält sie bis zum <c>DisposeAsync</c>. Was der Ablauf
    /// entscheidet, muss er danach lesen.</summary>
    Task<IAsyncDisposable> HaltenAsync(int turnierInstanzId, CancellationToken ct = default);
}
