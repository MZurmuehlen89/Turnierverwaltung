namespace Fussballturnierverwaltung.Domain.Enums;

/// <summary>Rolle eines Benutzers in einem Turnier (#847). Der App-Administrator steht bewusst nicht hier: Er gilt überall
/// und ist eine Eigenschaft des <c>Benutzerkonto</c>. Was eine Gruppe darf, regelt #659.</summary>
public enum Benutzergruppe
{
    Zuschauer = 0,
    Turnierhelfer = 1,
    Turnierleitung = 2
}
