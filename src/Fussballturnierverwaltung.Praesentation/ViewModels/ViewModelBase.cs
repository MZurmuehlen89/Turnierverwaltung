using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    public virtual Task AktivierenAsync() => Task.CompletedTask;

    /// <summary>Wartet, bis die Seite ihren DbContext nicht mehr benutzt; danach gibt die Navigation ihn frei (#850).
    /// Der Standard wartet auf <see cref="BefehleMitDatenbankzugriff"/>. Seiten, die auch ohne Befehl laden (Auswahl- oder
    /// Reiterwechsel), warten stattdessen auf ihren <see cref="DbContextReentrancySchutz"/>. Wirft nie: Fehler meldet
    /// der Vorgang selbst.</summary>
    public virtual async Task LaufendeArbeitAbwartenAsync() =>
        await Task.WhenAll(BefehleMitDatenbankzugriff.Select(b => b.ExecutionTask).OfType<Task>())
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

    /// <summary>Die Befehle der Seite, die ihren DbContext benutzen – aller Reiter, nicht nur des sichtbaren.</summary>
    protected virtual IReadOnlyList<IAsyncRelayCommand> BefehleMitDatenbankzugriff => [];
}
