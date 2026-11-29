using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Gastgeber (in Reihenfolge der Gastgeberliste) und Titelverteidiger eines Turniers samt ihren Namen — die
/// Namen braucht die Meldung, wenn ein Gruppenkopf keinen Platz mehr in den Lostöpfen findet (#487).</summary>
public sealed record GruppenkopfKandidaten(
    IReadOnlyList<int> GastgeberIds, IReadOnlyList<int> TitelverteidigerIds, IReadOnlyDictionary<int, string> Namen)
{
    public static GruppenkopfKandidaten Keine { get; } = new([], [], new Dictionary<int, string>());
}

public interface IAuslosungRepository : IRepository<Auslosung>
{
    Task<IReadOnlyList<Auslosung>> AlleNachInstanzAsync(int turnierInstanzId, CancellationToken ct = default);
    Task<Auslosung?> FindenNachIdMitDetailsAsync(int id, CancellationToken ct = default);

    /// <summary>Gastgeber (in Reihenfolge der Gastgeberliste) und Titelverteidiger des Turniers — für die festen
    /// Gruppenköpfe (#487).</summary>
    Task<GruppenkopfKandidaten> GruppenkopfKandidatenAsync(int turnierInstanzId, CancellationToken ct = default);

    /// <summary>Findet die zuletzt abgeschlossene Auslosung einer Runde (mit vollen Details). Als
    /// Repository-Methode statt in <see cref="AuslosungService"/> implementiert, damit
    /// <see cref="Spielplan.SpielplanService"/> sie ohne Abhängigkeit auf den Service selbst nutzen kann
    /// (vermeidet eine zirkuläre DI-Abhängigkeit, siehe Issue #306).</summary>
    Task<Auslosung?> FindenAbgeschlosseneNachRundeAsync(int turnierInstanzId, int turnierRundeId, CancellationToken ct = default);

    /// <summary>Die Mannschaften (mit Land) der zuletzt abgeschlossenen Auslosung einer Runde, ohne deren übrige
    /// Details; <c>null</c>, wenn die Runde keine abgeschlossene Auslosung hat (#608).</summary>
    Task<IReadOnlyList<Mannschaft>?> AusgeloesteMannschaftenAsync(int turnierInstanzId, int turnierRundeId, CancellationToken ct = default);

    Task ErgebnisseSetzenUndAbschliessenAsync(int auslosungId, IReadOnlyList<AuslosungsErgebnis> ergebnisse, CancellationToken ct = default);
    Task ErgebnisseLoeschenUndZuruecksetzenAsync(int auslosungId, CancellationToken ct = default);
}
