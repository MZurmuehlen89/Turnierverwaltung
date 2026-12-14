namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Reiht eine Aktion auf den nächsten Tick der Oberfläche ein (#610): ViewModels müssen manche Änderungen
/// erst nach der laufenden Bindungsoperation melden (#335, #447), kennen dafür aber keine <c>DispatcherQueue</c>.
/// Statisch, weil auch Zeilenobjekte und <see cref="SammlungsAbgleich"/> ohne DI darauf angewiesen sind.
/// <para>WinUI hinterlegt beim Start <b>einmal</b> seine Umsetzung (<see cref="Hinterlegen"/>). Ohne Hinterlegung geht
/// die Aktion an den aktuellen <see cref="SynchronizationContext"/> — im Web der Kontext der jeweiligen Sitzung, dort
/// darf <b>nichts</b> hinterlegt werden, sonst wirkt es auf alle Sitzungen. Fehlt der Kontext, weil der Aufruf aus einem
/// fremden Thread kommt (nach <c>ConfigureAwait(false)</c>, <c>Task.Run</c>), geht die Aktion an die Sitzung des
/// aktuellen Ablaufs (<see cref="SitzungFuerAblaufSetzen"/>, #794). Ohne beides passiert nichts. Die Aktion läuft nie
/// im Aufruf selbst, sondern immer später.</para></summary>
public static class OberflaechenTakt
{
    private static Action<Action, bool>? _umsetzung;

    // Je Browser-Sitzung (#794): fließt mit dem ExecutionContext auch in fremde Threads, die der Ablauf startet
    private static readonly AsyncLocal<Action<Action>?> _sitzung = new();

    /// <summary>Vom Start der Oberfläche einmal gesetzt; der zweite Wert ist „im Leerlauf“ (niedrige Priorität).</summary>
    public static void Hinterlegen(Action<Action, bool> umsetzung) => _umsetzung = umsetzung;

    /// <summary>Web (#794): reiht Aktionen dieses Ablaufs, die ohne <see cref="SynchronizationContext"/> kommen, bei der
    /// Sitzung ein. Gesetzt je eingehender Aktivität einer Browser-Sitzung.</summary>
    public static void SitzungFuerAblaufSetzen(Action<Action>? einreihen) => _sitzung.Value = einreihen;

    /// <param name="imLeerlauf">Erst nach dem laufenden Lade-/Layoutdurchgang (niedrige Priorität).</param>
    public static void Einreihen(Action aktion, bool imLeerlauf = false)
    {
        if (_umsetzung is { } umsetzung) umsetzung(aktion, imLeerlauf);
        else if (SynchronizationContext.Current is { } kontext) kontext.Post(_ => aktion(), null);
        else _sitzung.Value?.Invoke(aktion);
    }
}
