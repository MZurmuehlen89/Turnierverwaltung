namespace Fussballturnierverwaltung.Domain.Enums;

public enum Auslosungsart
{
    Zufall,
    NachSetzliste,
    NachToepfen,
    TopfZuordnung,
    GruppensiegerGegenGruppenzweite,
    // Wert 6 bleibt fest: gespeichert wird die Zahl, der frühere Wert 5 (Benutzerdefiniert, #562) ist entfallen.
    Manuell = 6
}
