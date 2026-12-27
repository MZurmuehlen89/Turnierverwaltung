using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Was die Turnierseiten anbieten (#659 K6, K7): dieselben Berechtigungen, die auch die Dienste prüfen.</summary>
internal static class TurnierRechte
{
    /// <summary>In diesem Turnier. Ohne gewähltes Turnier zählt, ob der Benutzer das Recht irgendwo hat.</summary>
    public static bool Darf(this IAktuellerBenutzer benutzer, Berechtigung berechtigung, TurnierInstanz? instanz) =>
        instanz is { Id: > 0 }
            ? benutzer.Aktuell.Darf(berechtigung, instanz.Id)
            : benutzer.Aktuell.DarfIrgendwo(berechtigung);
}
