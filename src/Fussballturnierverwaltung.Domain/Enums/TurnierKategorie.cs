namespace Fussballturnierverwaltung.Domain.Enums;

public enum TurnierKategorie
{
    Weltmeisterschaft,
    Kontinentalmeisterschaft,
    Vereinspokal,
    Liga,
    KleinesTurnier,
    Benutzerdefiniert,
    // Neue Werte nur ans Ende: gespeichert wird die Zahl. Anzeigereihenfolge: TurnierTexte.KategorieReihenfolge.
    Klubwettbewerb
}
