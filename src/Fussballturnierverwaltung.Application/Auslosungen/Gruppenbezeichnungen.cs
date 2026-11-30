using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Die Turnierregel für die Gruppenbezeichnung (#710): Hat ein Turnier mehrere Gruppenphasen, wechseln
/// sich Nummern und Buchstaben ab, beginnend mit Nummern; bei höchstens einer Gruppenphase bleiben es Buchstaben.
/// Gezählt werden alle Gruppenphasen des Turniers nach Reihenfolge, andere Rundenarten zählen nicht.
/// Die Regel steht nur hier.</summary>
public static class Gruppenbezeichnungen
{
    /// <summary>Für Editor und Validator: Rundenarten in Listenreihenfolge, <paramref name="index"/> ist die Runde.</summary>
    public static Gruppenbezeichnung Bestimmen(IReadOnlyList<Rundenart> artenInReihenfolge, int index)
    {
        if (index < 0 || index >= artenInReihenfolge.Count || artenInReihenfolge[index] != Rundenart.Gruppenphase)
            return Gruppenbezeichnung.Buchstaben;
        if (artenInReihenfolge.Count(a => a == Rundenart.Gruppenphase) < 2)
            return Gruppenbezeichnung.Buchstaben;

        int vorhergehende = artenInReihenfolge.Take(index).Count(a => a == Rundenart.Gruppenphase);
        return vorhergehende % 2 == 0 ? Gruppenbezeichnung.Nummern : Gruppenbezeichnung.Buchstaben;
    }

    /// <summary>Für gespeicherte Runden: sortiert nach <see cref="TurnierRunde.Reihenfolge"/>, die Runde wird über
    /// die Id gefunden. Fehlt sie in der Liste, gilt Buchstaben.</summary>
    public static Gruppenbezeichnung Bestimmen(TurnierRunde runde, IReadOnlyList<TurnierRunde> alleRunden)
    {
        var sortiert = alleRunden.OrderBy(r => r.Reihenfolge).ToList();
        int index = sortiert.FindIndex(r => r.Id == runde.Id);
        return Bestimmen(sortiert.Select(r => r.Rundenart).ToList(), index);
    }

    /// <summary>Die nächstgelegene vorhergehende Gruppenphase einer Zielrunde – die Quelle von „1. Gruppe A“ und
    /// der Gruppe je Mannschaft. <c>null</c>, wenn keine vorhergeht.</summary>
    public static TurnierRunde? VorhergehendeGruppenphase(TurnierRunde ziel, IEnumerable<TurnierRunde> alleRunden) =>
        alleRunden
            .Where(r => r.Rundenart == Rundenart.Gruppenphase && r.Reihenfolge < ziel.Reihenfolge)
            .MaxBy(r => r.Reihenfolge);
}
