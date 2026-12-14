using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Anzeige;

/// <summary>Anzeigenamen der Entscheidungsverfahren für beide Oberflächen (#794): WinUI über
/// <c>VerfahrenArtZuTextConverter</c>, Web direkt.</summary>
public static class VerfahrenTexte
{
    /// <summary>Ein neues Verfahren ohne Text fällt im Test auf (<c>VerfahrenTexteTests</c>), statt still den Enum-Namen
    /// („Elfmeterschiessen“) zu zeigen.</summary>
    public static string Name(VerfahrenArt art) => art switch
    {
        VerfahrenArt.VerlaengerungKlassisch => "Verlängerung (klassisch)",
        VerfahrenArt.GoldenGoal             => "Golden Goal",
        VerfahrenArt.SilverGoal             => "Silver Goal",
        VerfahrenArt.Elfmeterschiessen      => "Elfmeterschießen",
        VerfahrenArt.Wiederholungsspiel     => "Wiederholungsspiel",
        VerfahrenArt.Losentscheid           => "Losentscheid",
        VerfahrenArt.Muenzwurf              => "Münzwurf",
        _ => throw new ArgumentOutOfRangeException(nameof(art), art, "Verfahren ohne Anzeigenamen")
    };
}
