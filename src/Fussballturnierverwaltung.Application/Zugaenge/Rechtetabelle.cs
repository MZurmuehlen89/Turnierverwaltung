using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Eine Zeile der <see cref="Rechtetabelle"/>.</summary>
/// <param name="Modul">Anzeigetext, wie auch <paramref name="Aktion"/>, für die Übersicht „Was darf welche Rolle?“.</param>
/// <param name="Ab">Die kleinste Gruppe mit diesem Recht, jede größere hat es auch. null: nur der App-Administrator.</param>
public sealed record Recht(Berechtigung Berechtigung, string Modul, string Aktion, Benutzergruppe? Ab)
{
    public bool GiltFuer(Benutzergruppe gruppe) => gruppe >= Ab;
}

/// <summary>Welche Benutzergruppe was darf (#659), an dieser einen Stelle: Die Prüfung in den Diensten und die Übersicht in
/// der App lesen beide hier. Der App-Administrator darf alles und kommt deshalb nicht vor.</summary>
public static class Rechtetabelle
{
    /// <summary>In der Reihenfolge der Übersicht.</summary>
    public static IReadOnlyList<Recht> Alle { get; } =
    [
        // Ansehen gilt für alle: Sichtbar macht ein Turnier die Zuordnung oder seine Freigabe, geprüft im DbContext
        new(Berechtigung.TurniereAnsehen, "Turniere", "ansehen", Benutzergruppe.Zuschauer),
        new(Berechtigung.TurniereBearbeiten, "Turniere", "bearbeiten, Status ändern", Benutzergruppe.Turnierleitung),
        new(Berechtigung.TurniereVerwalten, "Turniere", "anlegen, klonen, löschen; Vorlagen", null),
        new(Berechtigung.AuslosungAnsehen, "Auslosung", "ansehen", Benutzergruppe.Zuschauer),
        new(Berechtigung.AuslosungDurchfuehren, "Auslosung", "durchführen, zurücksetzen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.SpielplanAnsehen, "Spielplan, Tabelle, Turnierbaum, Statistik", "ansehen", Benutzergruppe.Zuschauer),
        new(Berechtigung.SpielplanErzeugen, "Spielplan", "erzeugen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.ErgebnisseEintragen, "Ergebnisse", "eintragen, ändern", Benutzergruppe.Turnierhelfer),
        new(Berechtigung.ErgebnisseLoeschen, "Ergebnisse", "löschen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.SimulationAusfuehren, "Simulation, Einzelspiel", "ausführen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.TurniereExportieren, "Turnier-Export", "ausführen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.StammdatenVerwalten, "Stammdaten, Regelwerke, Ranglisten", "ansehen, bearbeiten, importieren", null),
        new(Berechtigung.HelferZuordnen, "Turnierteam", "Helfer und Zuschauer zuordnen", Benutzergruppe.Turnierleitung),
        new(Berechtigung.TurnierleitungZuordnen, "Turnierteam", "Turnierleitung zuordnen", null),
        new(Berechtigung.BenutzerVerwalten, "Benutzer", "anlegen, ändern, deaktivieren", null),
        new(Berechtigung.ProtokollAnsehen, "Anmeldeprotokoll", "einsehen", null),
    ];

    private static readonly Dictionary<Berechtigung, Recht> _jeBerechtigung = Alle.ToDictionary(r => r.Berechtigung);

    public static Recht Zu(Berechtigung berechtigung) => _jeBerechtigung[berechtigung];
}
