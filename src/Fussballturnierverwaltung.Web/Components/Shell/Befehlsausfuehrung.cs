using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Eine Fehlermeldung der Shell; <see cref="Wiederholen"/> gesetzt = der Befehl lässt sich erneut ausführen
/// (das Laden einer Seite).</summary>
public sealed record Fehlermeldung(string Text, Func<Task>? Wiederholen);

/// <summary>Führt die Befehle der Shell aus (Menü, Befehlsleiste, Flyouts), je <see cref="Rahmen"/> eine (#794). Ein
/// Fehler beendet nicht die Sitzung, wie es eine Ausnahme aus einem Klick täte, sondern steht als
/// <see cref="Meldung"/> über der Seite. Ausnahmen aus den Seiten selbst fängt die <c>ErrorBoundary</c> im Rahmen.</summary>
public sealed class Befehlsausfuehrung(ILogger logger)
{
    public Fehlermeldung? Meldung { get; private set; }

    /// <summary>Die Meldung hat sich geändert.</summary>
    public event Action? Geaendert;

    /// <param name="bedienung">Was der Nutzer ausgelöst hat, für Ablaufprotokoll und Meldung.</param>
    /// <param name="wiederholbar">Die Meldung bietet „Erneut laden“ an.</param>
    public async Task AusfuehrenAsync(ICommand? befehl, string bedienung, bool wiederholbar = false)
    {
        if (befehl is null || !befehl.CanExecute(null)) return;
        Ablaufprotokoll.Bedienung(bedienung);
        MeldungSetzen(null);
        try
        {
            if (befehl is IAsyncRelayCommand asynchron) await asynchron.ExecuteAsync(null);
            else befehl.Execute(null);
        }
        catch (Exception fehler)
        {
            logger.LogError(fehler, "Befehl fehlgeschlagen: {Bedienung}", bedienung);
            // Ohne Ausnahmetext (#843 K10): Er nennt Technisches, und am anderen Ende kann ein fremdes Handy sein
            MeldungSetzen(new Fehlermeldung($"„{bedienung}“ ist fehlgeschlagen. Einzelheiten stehen im Log.",
                wiederholbar ? () => AusfuehrenAsync(befehl, bedienung, wiederholbar) : null));
        }
    }

    public void MeldungSchliessen() => MeldungSetzen(null);

    private void MeldungSetzen(Fehlermeldung? meldung)
    {
        if (meldung is null && Meldung is null) return;
        Meldung = meldung;
        Geaendert?.Invoke();
    }
}
