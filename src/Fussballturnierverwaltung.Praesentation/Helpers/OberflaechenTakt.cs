namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Reiht eine Aktion auf den nächsten Tick der Oberfläche ein (#610): ViewModels müssen manche Änderungen
/// erst nach der laufenden Bindungsoperation melden (#335, #447), kennen dafür aber keine <c>DispatcherQueue</c>.
/// Statisch, weil auch Zeilenobjekte und <see cref="SammlungsAbgleich"/> ohne DI darauf angewiesen sind.
/// <para>WinUI hinterlegt beim Start <b>einmal</b> seine Umsetzung (<see cref="Hinterlegen"/>). Ohne Hinterlegung geht
/// die Aktion an den aktuellen <see cref="SynchronizationContext"/> — im Web der Kontext der jeweiligen Sitzung, dort
/// darf <b>nichts</b> hinterlegt werden, sonst wirkt es auf alle Sitzungen. Ohne Kontext passiert nichts. Die Aktion
/// läuft nie im Aufruf selbst, sondern immer später.</para></summary>
public static class OberflaechenTakt
{
    private static Action<Action, bool>? _umsetzung;

    /// <summary>Vom Start der Oberfläche einmal gesetzt; der zweite Wert ist „im Leerlauf“ (niedrige Priorität).</summary>
    public static void Hinterlegen(Action<Action, bool> umsetzung) => _umsetzung = umsetzung;

    /// <param name="imLeerlauf">Erst nach dem laufenden Lade-/Layoutdurchgang (niedrige Priorität).</param>
    public static void Einreihen(Action aktion, bool imLeerlauf = false)
    {
        if (_umsetzung is { } umsetzung) umsetzung(aktion, imLeerlauf);
        else SynchronizationContext.Current?.Post(_ => aktion(), null);
    }
}
