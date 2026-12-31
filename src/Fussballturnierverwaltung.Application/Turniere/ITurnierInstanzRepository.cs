using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Turniere;

public interface ITurnierInstanzRepository : IRepository<TurnierInstanz>
{
    Task<IReadOnlyList<TurnierInstanz>> AlleFindenMitVorlageAsync(CancellationToken ct = default);
    Task<TurnierInstanz?> FindenNachIdMitRundenAsync(int id, CancellationToken ct = default);
    /// <summary>Hält die Turniersperre, während die Definition geändert wird (#656). Wirft
    /// <see cref="Konflikte.KonfliktException"/>, wenn sie seit dem Laden fremd geändert oder gelöscht wurde.</summary>
    Task<IAsyncDisposable> DefinitionSperrenAsync(int id, CancellationToken ct = default);
    /// <summary>Holt die ganze Definition neu, auch in schon geladene Objekte; <c>false</c>, wenn es das Turnier nicht mehr
    /// gibt.</summary>
    Task<bool> AuffrischenAsync(int id, CancellationToken ct = default);
    Task<IReadOnlyList<TurnierInstanz>> AlleNachStatusFindenAsync(TurnierStatus status, CancellationToken ct = default);
    /// <summary>Alle Vorlagen mit Runden und Übergangsregeln, unverfolgt und auch dann, wenn der Benutzer Vorlagen sonst nicht
    /// sieht (#659).</summary>
    Task<IReadOnlyList<TurnierInstanz>> VorlagenMitUebergaengenAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TurnierRunde>> RundenErsetzenAsync(int instanzId, IReadOnlyList<TurnierRunde> neueRunden, CancellationToken ct = default);
    Task<IReadOnlyList<int>> GastgeberIdsAsync(int instanzId, CancellationToken ct = default);
    Task GastgeberErsetzenAsync(int instanzId, IReadOnlyCollection<int> mannschaftIds, CancellationToken ct = default);
    Task<IReadOnlyList<int>> TitelverteidigerIdsAsync(int instanzId, CancellationToken ct = default);
    /// <summary>#577: wie <see cref="GastgeberErsetzenAsync"/> für die Titelverteidiger.</summary>
    Task TitelverteidigerErsetzenAsync(int instanzId, IReadOnlyCollection<int> mannschaftIds, CancellationToken ct = default);
    /// <summary>#679: der gültige <c>StaerkeSeed</c> des Turniers. Ist keiner gesetzt oder hat das Turnier kein Ergebnis
    /// (neuer Durchlauf), wird <paramref name="kandidat"/> gespeichert und zurückgegeben; sonst bleibt der Seed.</summary>
    Task<int> StaerkeSeedSichernAsync(int instanzId, int kandidat, CancellationToken ct = default);
    Task LoeschenMitSpielen(int id, CancellationToken ct = default);

    /// <summary>Issue #294: vollständiger Objektgraph für <see cref="TurnierKlonService"/> — Runden inkl.
    /// ihrer ausgehenden Übergangsregeln sowie Verbandsquoten (nie Spiele/Auslosungen/SimulationsLaeufe,
    /// ein Klon kopiert nur die Struktur, nie Spieldaten).</summary>
    Task<TurnierInstanz?> FindenNachIdMitVollstaendigenDatenAsync(int id, CancellationToken ct = default);
}
