using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Wer beim automatischen Befüllen der Lostöpfe vorab in Topf 1 kommt (#577): die festen Gruppenköpfe (#487) und
/// je nach <see cref="Topfregel"/> der Runde die Titelverteidiger und die Meister der bestplatzierten Länder.
/// Zustandslos — die Daten (Gastgeber, Titelverteidiger, Meister je Land) liefert der Aufrufer.</summary>
public static class Topf1Vorgabe
{
    /// <param name="meisterJeLand">Meister je Land in der Reihenfolge der Länder-Rangliste; <c>null</c> für ein Land
    /// ohne Liga-Rangliste oder mit leerer Rangliste.</param>
    /// <param name="teilnehmerIds">Teilnehmerkreis der Runde; <c>null</c>, wenn er noch nicht feststeht. Ein Meister
    /// außerhalb davon zählt nicht.</param>
    public static IReadOnlyList<int> Bestimmen(
        TurnierRunde runde,
        IReadOnlyList<int> gastgeberIds,
        IReadOnlyList<int> titelverteidigerIds,
        IReadOnlyList<int?> meisterJeLand,
        IReadOnlySet<int>? teilnehmerIds = null)
    {
        var koepfe = Gruppenkoepfe.Bestimmen(runde, gastgeberIds, titelverteidigerIds);
        var vorab  = gastgeberIds.Where(koepfe.ContainsKey).ToList();

        foreach (int tv in titelverteidigerIds)
            if (!vorab.Contains(tv) && (koepfe.ContainsKey(tv) || runde.Topfregel != Topfregel.NachRangliste))
                vorab.Add(tv);

        if (runde.Topfregel == Topfregel.TitelverteidigerUndMeisterTopLaender)
            vorab.AddRange(MeisterDerTopLaender(runde.MeisterTopLaenderAnzahl ?? 0, meisterJeLand, vorab, teilnehmerIds));
        return vorab;
    }

    // Die ersten <anzahl> brauchbaren Meister: ein Land ohne Meister, ein Meister, der schon vorab steht (Titelverteidiger
    // und Meister zugleich, CL 2023/24), oder einer außerhalb des Teilnehmerkreises zählt nicht — das nächste Land rückt nach.
    private static IEnumerable<int> MeisterDerTopLaender(
        int anzahl, IReadOnlyList<int?> meisterJeLand, List<int> vorab, IReadOnlySet<int>? teilnehmerIds) =>
        meisterJeLand
            .OfType<int>()
            .Where(id => !vorab.Contains(id) && (teilnehmerIds is null || teilnehmerIds.Contains(id)))
            .Distinct()
            .Take(anzahl);
}
