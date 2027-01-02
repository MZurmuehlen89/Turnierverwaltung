using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Ein Entscheidungsspiel, das nach dem Tabellenstand bestehen soll. <see cref="Vorhanden"/> ist das
/// passende angesetzte Spiel (sonst <c>null</c>: anzulegen).</summary>
public sealed record EntscheidungsspielSoll(
    Platzgrenze Grenze, Mannschaft BesserPlatziert, Mannschaft SchlechterPlatziert, EntscheidungsspielPaarung? Vorhanden);

/// <summary>Bestimmt aus einer Tabelle, welche Entscheidungsspiele anstehen (#484). Die Tabelle ist sortiert und
/// trägt <see cref="TabellenEintrag.Gleichstandsstufe"/>; ob alle regulären Spiele gespielt sind, prüft der
/// Aufrufer.</summary>
public static class EntscheidungsspielBedarf
{
    /// <summary>Je Gleichstandsstufe von oben nach unten: die gespielten Spiele an ihren Grenzen und das nächste
    /// ausstehende. Dahinter liegende Grenzen derselben Stufe folgen erst nach dessen Ergebnis (K2).</summary>
    public static IReadOnlyList<EntscheidungsspielSoll> Ermitteln(
        IReadOnlyList<TabellenEintrag> tabelle, IReadOnlyList<Platzgrenze> grenzen,
        IReadOnlyList<EntscheidungsspielPaarung> angesetzt)
    {
        var soll = new List<EntscheidungsspielSoll>();
        var stufenMitOffenemSpiel = new HashSet<int>();
        foreach (var grenze in grenzen.OrderBy(g => g.Platz))
        {
            if (GemeinsameStufe(tabelle, grenze.Platz) is not { } stufe || stufenMitOffenemSpiel.Contains(stufe))
                continue;

            var (oben, unten) = (tabelle[grenze.Platz - 1].Mannschaft, tabelle[grenze.Platz].Mannschaft);
            var vorhanden = angesetzt.FirstOrDefault(p => p.Platz == grenze.Platz && p.Spielt(oben.Id, unten.Id));
            soll.Add(new EntscheidungsspielSoll(grenze, oben, unten, vorhanden));
            if (vorhanden is not { Entschieden: true }) stufenMitOffenemSpiel.Add(stufe);
        }
        return soll;
    }

    /// <summary>Welche Ränge das Team auf <paramref name="rang"/> durch ausstehende Entscheidungsspiele noch
    /// erreichen kann: beide Plätze jeder offenen Grenze, auch über mehrere hintereinander.</summary>
    public static (int Von, int Bis) Rangbereich(
        IReadOnlyList<TabellenEintrag> tabelle, IReadOnlyList<Platzgrenze> grenzen,
        IReadOnlyList<EntscheidungsspielPaarung> angesetzt, int rang)
    {
        int von = rang, bis = rang;
        while (IstOffen(von - 1)) von--;
        while (IstOffen(bis)) bis++;
        return (von, bis);

        bool IstOffen(int platz) =>
            grenzen.Any(g => g.Platz == platz)
            && GemeinsameStufe(tabelle, platz) is not null
            && !angesetzt.Any(p => p.Entschieden && p.Platz == platz
                                   && p.Spielt(tabelle[platz - 1].Mannschaft.Id, tabelle[platz].Mannschaft.Id));
    }

    private static int? GemeinsameStufe(IReadOnlyList<TabellenEintrag> tabelle, int platz)
    {
        if (platz < 1 || platz >= tabelle.Count) return null;
        return tabelle[platz - 1].Gleichstandsstufe is { } stufe && tabelle[platz].Gleichstandsstufe == stufe ? stufe : null;
    }
}

/// <summary>Stand einer Tabelle (Liga oder Gruppe) in Bezug auf Entscheidungsspiele.
/// <see cref="Ausgespielt"/>: alle regulären Spiele haben ein Ergebnis.</summary>
public sealed record EntscheidungsspielStand(
    int? GruppenNummer, IReadOnlyList<TabellenEintrag> Tabelle, IReadOnlyList<Platzgrenze> Grenzen,
    IReadOnlyList<EntscheidungsspielPaarung> Angesetzt, bool Ausgespielt)
{
    public IReadOnlyList<EntscheidungsspielSoll> Soll() =>
        Ausgespielt ? EntscheidungsspielBedarf.Ermitteln(Tabelle, Grenzen, Angesetzt) : [];
}
