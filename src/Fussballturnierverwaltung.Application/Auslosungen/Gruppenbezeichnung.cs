namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Wie die Gruppen einer Gruppenphase heißen (#710). Wird nie gespeichert, sondern aus der Rundenliste
/// abgeleitet (<see cref="Gruppenbezeichnungen"/>) – deshalb nicht in <c>Domain/Enums</c>.</summary>
public enum Gruppenbezeichnung
{
    Buchstaben,
    Nummern,
}
