using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Anzeige;

/// <summary>Anzeigenamen der Entscheidungsverfahren für beide Oberflächen (#794): WinUI über
/// <c>VerfahrenArtZuTextConverter</c>, Web direkt.</summary>
public static class VerfahrenTexte
{
    public static string VerfahrenAnzeigeName(VerfahrenArt art) => art switch
    {
        VerfahrenArt.VerlaengerungKlassisch => "Verlängerung (klassisch)",
        VerfahrenArt.GoldenGoal             => "Golden Goal",
        VerfahrenArt.SilverGoal             => "Silver Goal",
        VerfahrenArt.Elfmeterschiessen      => "Elfmeterschießen",
        VerfahrenArt.Wiederholungsspiel     => "Wiederholungsspiel",
        VerfahrenArt.Losentscheid           => "Losentscheid",
        VerfahrenArt.Muenzwurf              => "Münzwurf",
        _                                   => art.ToString()
    };
}
