namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Was ein Benutzer tun kann (#659): Modul plus Aktion. Menü, Befehle und Dienste fragen nur danach, nie nach der
/// Benutzergruppe. Wer was darf, steht allein in der <see cref="Rechtetabelle"/>.</summary>
public enum Berechtigung
{
    TurniereAnsehen,
    TurniereBearbeiten,

    /// <summary>Anlegen, klonen, löschen und alles rund um Vorlagen, auch der Statuswechsel zur Vorlage und zurück.</summary>
    TurniereVerwalten,

    AuslosungAnsehen,
    AuslosungDurchfuehren,
    SpielplanAnsehen,
    SpielplanErzeugen,

    /// <summary>Eintragen und ändern, samt allem, was dabei von selbst nachzieht: Folgerunden, Finale, Turnierbaum.</summary>
    ErgebnisseEintragen,

    ErgebnisseLoeschen,

    /// <summary>Im Turnier und als Einzelspiel. Das Einzelspiel gehört zu keinem Turnier: Dafür reicht das Recht in
    /// irgendeinem.</summary>
    SimulationAusfuehren,

    TurniereExportieren,

    /// <summary>Mannschaften, Länder, Verbände, Regelwerke und Ranglisten. Lesen für Auswahllisten braucht sie nicht.</summary>
    StammdatenVerwalten,

    HelferZuordnen,
    TurnierleitungZuordnen,
    BenutzerVerwalten,

    /// <summary>Das Anmeldeprotokoll (#846).</summary>
    ProtokollAnsehen
}
