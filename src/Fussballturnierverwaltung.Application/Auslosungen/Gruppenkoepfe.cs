using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Feste Gruppenköpfe der Gruppenphase (Issue #487): Gastgeber und Titelverteidiger führen die an der Runde
/// vorgegebenen Gruppen an (EM 2024: Gastgeber A; WM 2026: Gastgeber A, B, D; Copa América 2024: Titelverteidiger A,
/// Gastgeber C). Das Programm legt sie selbst in Topf 1 (beim Anlegen der Töpfe, nach dem Zurücksetzen und spätestens
/// beim Auslosen) und behandelt sie beim Auslosen wie Gesetzte.
/// Gruppen zählen ab 1 (A = 1).</summary>
public static class Gruppenkoepfe
{
    /// <summary>Gruppe (ab 0) je Mannschafts-Id. Die Gastgeber bekommen die Gastgeber-Gruppen in der Reihenfolge der
    /// Gastgeberliste, überzählige Gastgeber keine. Der Titelverteidiger bekommt seine Gruppe nur, wenn er nicht
    /// selbst Gastgeber ist; bei mehreren Titelverteidigern (#577) gilt die Gruppe für den ersten.</summary>
    public static IReadOnlyDictionary<int, int> Bestimmen(
        TurnierRunde runde, IReadOnlyList<int> gastgeberIds, IReadOnlyList<int> titelverteidigerIds)
    {
        var gruppeJeMannschaft = new Dictionary<int, int>();
        if (runde.Rundenart != Rundenart.Gruppenphase) return gruppeJeMannschaft;

        foreach (var (gastgeber, gruppe) in gastgeberIds.Zip(runde.GastgeberGruppen))
            gruppeJeMannschaft.TryAdd(gastgeber, gruppe - 1);
        if (titelverteidigerIds.Count > 0 && runde.TitelverteidigerGruppe is { } tvGruppe)
            gruppeJeMannschaft.TryAdd(titelverteidigerIds[0], tvGruppe - 1);
        return gruppeJeMannschaft;
    }

    /// <summary>Legt die Gruppenköpfe, die noch in keinem Lostopf liegen, in den ersten Topf — solange die Töpfe
    /// zusammen weniger als <paramref name="hoechstens"/> Teams enthalten (<c>null</c> oder 0 = ohne Grenze).
    /// Liefert, ob ein Topf sich geändert hat, und die Köpfe, die keinen Platz mehr fanden.</summary>
    public static (bool Geaendert, IReadOnlyList<int> OhnePlatz) Einlegen(
        IReadOnlyDictionary<int, int> koepfe, IEnumerable<Lostopf> lostoepfe, int? hoechstens)
    {
        var toepfe = lostoepfe.OrderBy(l => l.Reihenfolge).ToList();
        if (toepfe.Count == 0) return (false, [.. koepfe.Keys]);

        var eintraege = toepfe.SelectMany(l => l.Eintraege).ToList();
        var fehlende  = koepfe.Keys.Where(id => !eintraege.Any(e => e.MannschaftId == id)).ToList();
        int frei      = hoechstens is > 0 ? Math.Max(0, hoechstens.Value - eintraege.Count) : fehlende.Count;

        var eingelegt = fehlende.Take(frei).ToList();
        foreach (int id in eingelegt)
            toepfe[0].Eintraege.Add(new LostopfEintrag { LostopfId = toepfe[0].Id, MannschaftId = id });
        return (eingelegt.Count > 0, [.. fehlende.Skip(eingelegt.Count)]);
    }

    /// <summary>Gruppen als Text in der Bezeichnung der Runde (#710): „A, B, D“ bzw. „1, 2, 4“.</summary>
    public static string AlsText(IEnumerable<int> gruppen, Gruppenbezeichnung bezeichnung = Gruppenbezeichnung.Buchstaben) =>
        string.Join(", ", gruppen.Select(g => GruppenKennung.Kennung(g, bezeichnung)));

    /// <summary>Liest „A, B, D“ (auch „ABD“, „a b d“) als Gruppen ab 1 – bei <see cref="Gruppenbezeichnung.Nummern"/>
    /// „1, 2, 4“ (durch Komma, Semikolon oder Leerzeichen getrennte Zahlen, „12“ ist Gruppe 12). Leer ergibt eine leere
    /// Liste. Liefert <c>null</c> und einen Fehlertext bei unbekannten Zeichen, doppelten Gruppen oder einer Gruppe
    /// jenseits von <paramref name="gruppenAnzahl"/>.</summary>
    public static IReadOnlyList<int>? AusText(
        string? text, int? gruppenAnzahl, out string? fehler, Gruppenbezeichnung bezeichnung = Gruppenbezeichnung.Buchstaben)
    {
        fehler = null;
        var gruppen = new List<int>();
        var eintraege = bezeichnung == Gruppenbezeichnung.Nummern ? Zahlen(text) : Buchstaben(text);
        foreach (string eintrag in eintraege)
        {
            if (!GruppeLesen(eintrag, bezeichnung, out int gruppe))
            {
                fehler = bezeichnung == Gruppenbezeichnung.Nummern
                    ? $"„{eintrag}“ ist keine Gruppe — Gruppen als Zahlen angeben, z. B. „1, 2, 4“."
                    : $"„{eintrag}“ ist keine Gruppe — Gruppen als Buchstaben angeben, z. B. „A, B, D“.";
                return null;
            }
            string name = GruppenKennung.Kennung(gruppe, bezeichnung);
            if (gruppen.Contains(gruppe))
            {
                fehler = $"Gruppe {name} ist doppelt angegeben.";
                return null;
            }
            if (gruppe > gruppenAnzahl)
            {
                fehler = $"Gruppe {name} gibt es bei {gruppenAnzahl} Gruppen nicht.";
                return null;
            }
            gruppen.Add(gruppe);
        }
        return gruppen;
    }

    // Buchstaben stehen auch ohne Trenner nebeneinander („ABD“); jedes Zeichen ist eine Gruppe.
    private static IEnumerable<string> Buchstaben(string? text) =>
        (text ?? "").ToUpperInvariant().Where(z => z is not (',' or ';') && !char.IsWhiteSpace(z)).Select(z => z.ToString());

    private static IEnumerable<string> Zahlen(string? text) =>
        (text ?? "").Split([',', ';', ' ', '	'], StringSplitOptions.RemoveEmptyEntries);

    private static bool GruppeLesen(string eintrag, Gruppenbezeichnung bezeichnung, out int gruppe)
    {
        gruppe = 0;
        if (bezeichnung == Gruppenbezeichnung.Nummern)
            return eintrag.All(char.IsAsciiDigit) && int.TryParse(eintrag, out gruppe) && gruppe > 0;

        if (eintrag.Length == 1 && eintrag[0] is >= 'A' and <= 'Z') gruppe = eintrag[0] - 'A' + 1;
        return gruppe > 0;
    }

    /// <summary>Widersprüche zwischen den Vorgaben einer Runde, oder <c>null</c>.</summary>
    public static string? Widerspruch(
        IReadOnlyList<int> gastgeberGruppen, int? titelverteidigerGruppe, int? gruppenAnzahl,
        Gruppenbezeichnung bezeichnung = Gruppenbezeichnung.Buchstaben)
    {
        if (gastgeberGruppen.Concat(titelverteidigerGruppe is { } t ? [t] : []).Any(g => g < 1 || g > gruppenAnzahl))
            return $"Die Gruppenköpfe nennen eine Gruppe, die es bei {gruppenAnzahl ?? 0} Gruppen nicht gibt.";
        if (titelverteidigerGruppe is { } tv && gastgeberGruppen.Contains(tv))
            return $"{GruppenKennung.Name(tv, bezeichnung)} ist für Gastgeber und Titelverteidiger zugleich vorgesehen.";
        return null;
    }
}
