using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Bildet aus Turnieren die flache Liste der sichtbaren Zeilen Kategorie → Wettbewerb → Turnier (#551). Hat ein
/// Wettbewerb nur ein Turnier, steht es direkt unter der Kategorie.</summary>
public static class TurnierGruppierung
{
    public static IReadOnlyList<TurnierListenzeile> Zeilen(
        IEnumerable<TurnierInstanz> turniere, bool vorlagen, bool suche, TurnierGruppenzustand zustand)
    {
        var liste = turniere.ToList();
        List<TurnierListenzeile> zeilen = [];
        foreach (var kategorie in TurnierTexte.KategorieReihenfolge)
        {
            var inKategorie = liste.Where(t => t.Kategorie == kategorie).ToList();
            if (inKategorie.Count == 0) continue;

            var schluessel = KategorieSchluessel(vorlagen, kategorie);
            // Eine Suche öffnet alles, ohne den gemerkten Zustand zu ändern
            bool offen = suche || zustand.IstAufgeklappt(schluessel, standard: true);
            zeilen.Add(Gruppe(schluessel, ebene: 0, TurnierTexte.Kategorie(kategorie), inKategorie.Count, offen));
            if (offen) WettbewerbeAnfuegen(zeilen, inKategorie, vorlagen, suche, zustand);
        }
        return zeilen;
    }

    /// <summary>Die Gruppen, die offen sein müssen, damit <paramref name="turnier"/> sichtbar ist.</summary>
    public static IReadOnlyList<string> Pfad(TurnierInstanz turnier)
    {
        bool vorlage = turnier.Status == TurnierStatus.Vorlage;
        return [KategorieSchluessel(vorlage, turnier.Kategorie), WettbewerbSchluessel(vorlage, turnier.Kategorie, Wettbewerb(turnier))];
    }

    /// <summary>Bei Vorlagen der Name; bei Turnieren der Name ohne angehängte Saison („FIFA WM 2026“ → „FIFA WM“).</summary>
    public static string Wettbewerb(TurnierInstanz turnier)
    {
        var name = turnier.Name.Trim();
        var saison = turnier.SaisonOderJahr.Trim();
        if (turnier.Status == TurnierStatus.Vorlage || saison.Length == 0
            || !name.EndsWith(" " + saison, StringComparison.OrdinalIgnoreCase)) return name;
        return name[..^saison.Length].TrimEnd();
    }

    private static void WettbewerbeAnfuegen(
        List<TurnierListenzeile> zeilen, List<TurnierInstanz> turniere, bool vorlagen, bool suche, TurnierGruppenzustand zustand)
    {
        var wettbewerbe = turniere.GroupBy(Wettbewerb, StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase);
        foreach (var wettbewerb in wettbewerbe)
        {
            if (wettbewerb.Count() == 1)
            {
                zeilen.Add(Eintrag(wettbewerb.First(), ebene: 1));
                continue;
            }

            var schluessel = WettbewerbSchluessel(vorlagen, turniere[0].Kategorie, wettbewerb.Key);
            bool offen = suche || zustand.IstAufgeklappt(schluessel, standard: false);
            zeilen.Add(Gruppe(schluessel, ebene: 1, wettbewerb.Key, wettbewerb.Count(), offen));
            if (!offen) continue;
            zeilen.AddRange(wettbewerb.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(t => t.Variante, StringComparer.CurrentCultureIgnoreCase)
                .Select(t => Eintrag(t, ebene: 2)));
        }
    }

    private static string KategorieSchluessel(bool vorlagen, TurnierKategorie kategorie) =>
        $"{(vorlagen ? "Vorlagen" : "Turniere")}|{kategorie}";

    private static string WettbewerbSchluessel(bool vorlagen, TurnierKategorie kategorie, string wettbewerb) =>
        $"{KategorieSchluessel(vorlagen, kategorie)}|{wettbewerb.ToUpperInvariant()}";

    private static TurnierListenzeile Gruppe(string schluessel, int ebene, string titel, int anzahl, bool offen) =>
        new() { Schluessel = schluessel, Ebene = ebene, Titel = titel, Anzahl = anzahl, Aufgeklappt = offen };

    private static TurnierListenzeile Eintrag(TurnierInstanz turnier, int ebene)
    {
        // Unter seinem Wettbewerb unterscheidet eine Vorlage nur die Variante
        bool nurVariante = ebene == 2 && turnier.Status == TurnierStatus.Vorlage && !string.IsNullOrWhiteSpace(turnier.Variante);
        return new()
        {
            Schluessel = $"Turnier|{turnier.Id}",
            Turnier = turnier,
            Ebene = ebene,
            Titel = nurVariante ? turnier.Variante : turnier.Name,
            Untertitel = nurVariante ? "" : TurnierTexte.ListenUntertitel(turnier),
        };
    }
}
