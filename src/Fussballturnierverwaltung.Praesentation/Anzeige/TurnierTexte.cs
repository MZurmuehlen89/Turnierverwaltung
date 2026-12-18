using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Anzeige;

/// <summary>Anzeigetexte zu Turnieren für beide Oberflächen (#799): WinUI über die Konverter, Web direkt.</summary>
public static class TurnierTexte
{
    public static string Kategorie(TurnierKategorie kategorie) => kategorie switch
    {
        TurnierKategorie.Weltmeisterschaft        => "Weltmeisterschaft",
        TurnierKategorie.Kontinentalmeisterschaft => "Kontinentalmeisterschaft",
        TurnierKategorie.Vereinspokal             => "Vereinspokal",
        TurnierKategorie.Liga                     => "Liga",
        TurnierKategorie.KleinesTurnier           => "Kleines Turnier",
        TurnierKategorie.Benutzerdefiniert        => "Benutzerdefiniert",
        _                                         => kategorie.ToString()
    };

    /// <summary>Zweite Zeile eines Eintrags in der Turnierliste (#367): bei Vorlagen die
    /// <see cref="TurnierInstanz.Variante"/> (unterscheidet gleichnamige Vorlagen wie „FIFA WM“), sonst
    /// „Status · Saison“.</summary>
    public static string ListenUntertitel(TurnierInstanz instanz)
    {
        if (instanz.Status == TurnierStatus.Vorlage)
            return string.IsNullOrWhiteSpace(instanz.Variante) ? "Vorlage" : instanz.Variante;
        return $"{TurnierStatusText.StatusAnzeigeName(instanz.Status)} · {instanz.SaisonOderJahr}";
    }
}
