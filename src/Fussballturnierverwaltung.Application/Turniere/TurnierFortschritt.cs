namespace Fussballturnierverwaltung.Application.Turniere;

public record TurnierFortschritt(
    int RundenAbgeschlossen,
    int RundenGesamt,
    int SpieleGespielt,
    int SpieleGesamt,
    DateTime? ErzeugtAm = null,
    int? ErzeugtVonNummer = null);
