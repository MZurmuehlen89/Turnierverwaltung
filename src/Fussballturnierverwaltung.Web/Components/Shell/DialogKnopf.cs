namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Rolle eines Knopfs im <see cref="RueckfrageDialog"/>, benannt wie die Knöpfe des <c>ContentDialog</c> in
/// WinUI. „Schließen“ (Abbrechen) hat jeder Dialog; er liefert auch Escape und das Ende der Sitzung.</summary>
public enum DialogKnopfRolle
{
    Primaer,
    Sekundaer,
    Schliessen,
}

public sealed record DialogKnopf(string Text, DialogKnopfRolle Rolle);
