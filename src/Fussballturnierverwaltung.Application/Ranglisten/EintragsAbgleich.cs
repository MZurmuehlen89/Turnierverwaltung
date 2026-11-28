namespace Fussballturnierverwaltung.Application.Ranglisten;

/// <summary>Gleicht eine Eintragsliste per Schlüssel mit dem Soll ab (#729): vorhandene Einträge werden geändert,
/// fehlende entfernt, neue angelegt. Statt Löschen und Neuanlegen, damit die Ids der verbleibenden Einträge bleiben.</summary>
public static class EintragsAbgleich
{
    public static void Abgleichen<TEintrag, TSoll>(
        ICollection<TEintrag> vorhanden,
        IEnumerable<TSoll> soll,
        Func<TEintrag, int> schluesselVorhanden,
        Func<TSoll, int> schluesselSoll,
        Func<TSoll, TEintrag> neuAnlegen,
        Action<TEintrag, TSoll> uebernehmen)
    {
        var sollListe = soll.ToList();
        var sollSchluessel = sollListe.Select(schluesselSoll).ToHashSet();
        foreach (var ueberzaehlig in vorhanden.Where(e => !sollSchluessel.Contains(schluesselVorhanden(e))).ToList())
            vorhanden.Remove(ueberzaehlig);

        var bestehend = vorhanden.ToDictionary(schluesselVorhanden);
        foreach (var eintrag in sollListe)
        {
            if (!bestehend.TryGetValue(schluesselSoll(eintrag), out var ziel))
            {
                ziel = neuAnlegen(eintrag);
                vorhanden.Add(ziel);
            }
            uebernehmen(ziel, eintrag);
        }
    }
}
