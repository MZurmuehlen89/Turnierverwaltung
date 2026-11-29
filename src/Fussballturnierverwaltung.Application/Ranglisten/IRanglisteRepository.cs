using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;

namespace Fussballturnierverwaltung.Application.Ranglisten;

public interface IRanglisteRepository : IRepository<Rangliste>
{
    Task<IReadOnlyList<Rangliste>> AlleFindenMitEintraegenAsync(CancellationToken ct = default);
    Task<Rangliste?> FindenNachIdMitEintraegenAsync(int id, CancellationToken ct = default);

    /// <summary>Platz je Mannschaft in der Rangliste <paramref name="ranglisteId"/> (Issue #354); leer, wenn es sie
    /// nicht gibt.</summary>
    Task<IReadOnlyDictionary<int, int>> PlaetzeAsync(int ranglisteId, CancellationToken ct = default);

    /// <summary>Die Rangliste samt Einträgen und Abschnitten, ohne Mannschaften und ohne Änderungsverfolgung
    /// (Issue #393); <c>null</c>, wenn es sie nicht gibt.</summary>
    Task<Rangliste?> MitAbschnittenAsync(int ranglisteId, CancellationToken ct = default);

    /// <summary>Die Ligapyramiden, auf die ein Land verweist (#572), samt Abschnitten und den Einträgen der Vereine
    /// genau dieses Landes, ohne Mannschaften und ohne Änderungsverfolgung (Issue #384).</summary>
    Task<IReadOnlyList<Rangliste>> LigapyramidenDerLaenderAsync(CancellationToken ct = default);

    /// <summary>Der Meister je Land in der Reihenfolge der Länder-Rangliste <paramref name="laenderRanglisteId"/> (#577):
    /// Platz 1 der Liga-Rangliste des Landes (<c>Land.Rangliste</c>). <c>null</c> für ein Land ohne Liga-Rangliste oder
    /// mit leerer Rangliste; leer, wenn es die Länder-Rangliste nicht gibt.</summary>
    Task<IReadOnlyList<int?>> MeisterJeLandAsync(int laenderRanglisteId, CancellationToken ct = default);

    Task SpeichernAenderungenAsync(CancellationToken ct = default);
}
