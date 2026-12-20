using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Anzeige;

/// <summary>Anzeigetexte zu Runden für beide Oberflächen (#816): WinUI über den Konverter, Web direkt.</summary>
public static class RundenTexte
{
    public static string Rundenart(Rundenart rundenart) => rundenart switch
    {
        Domain.Enums.Rundenart.Liga             => "Liga",
        Domain.Enums.Rundenart.Gruppenphase     => "Gruppenphase",
        Domain.Enums.Rundenart.TopfLiga         => "Topf-Liga (Swiss-Modell)",
        Domain.Enums.Rundenart.KoRunde          => "K.o.-Runde",
        Domain.Enums.Rundenart.SchweizerSystem  => "Schweizer System",
        Domain.Enums.Rundenart.Finale           => "Finale",
        Domain.Enums.Rundenart.SpielUmPlatzDrei => "Spiel um Platz 3",
        _                                       => rundenart.ToString()
    };
}
