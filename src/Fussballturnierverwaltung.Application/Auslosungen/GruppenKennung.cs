namespace Fussballturnierverwaltung.Application.Auslosungen;

/// <summary>Anzeige einer Gruppe nach <see cref="Gruppenbezeichnung"/> (#710): „C“ bzw. „3“, „Gruppe C“ bzw.
/// „Gruppe 3“. Für Anzeigen – das Schlüsselformat der gespeicherten Namen bleibt
/// <see cref="GruppenHerkunft.Buchstabe"/>.</summary>
public static class GruppenKennung
{
    public static string Kennung(int gruppenNr, Gruppenbezeichnung art) =>
        art == Gruppenbezeichnung.Nummern ? gruppenNr.ToString() : GruppenHerkunft.Buchstabe(gruppenNr);

    public static string Name(int gruppenNr, Gruppenbezeichnung art) => $"Gruppe {Kennung(gruppenNr, art)}";
}
