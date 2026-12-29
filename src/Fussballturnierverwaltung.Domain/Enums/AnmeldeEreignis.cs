namespace Fussballturnierverwaltung.Domain.Enums;

/// <summary>Was im Anmeldeprotokoll steht (#846). Die Zahlen liegen in der Datenbank.</summary>
public enum AnmeldeEreignis
{
    Angemeldet = 1,
    Abgelehnt = 2,
    /// <summary>Zu viele falsche PINs.</summary>
    Gesperrt = 3,
    Abgemeldet = 4,
    Deaktiviert = 5,
    NeuerCode = 6,
    Anonymisiert = 7
}
