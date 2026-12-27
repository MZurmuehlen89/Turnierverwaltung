using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    public virtual Task AktivierenAsync() => Task.CompletedTask;

    /// <summary>Wartet, bis die Seite ihren DbContext nicht mehr benutzt; danach gibt die Navigation ihn frei (#850).
    /// Der Standard wartet auf laufende Befehle der Befehlsleiste. Seiten, die auch ohne Befehl laden (Auswahl- oder
    /// Reiterwechsel), warten stattdessen auf ihren <see cref="DbContextReentrancySchutz"/>. Wirft nie: Fehler meldet
    /// der Vorgang selbst.</summary>
    public virtual Task LaufendeArbeitAbwartenAsync() =>
        this is IRibbonAware ribbon
            ? BefehleAbwartenAsync([
                ribbon.NeuBefehl, ribbon.SpeichernBefehl, ribbon.AbbrechenBefehl, ribbon.LoeschenBefehl,
                .. ribbon.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.Befehl)])
            : Task.CompletedTask;

    protected static async Task BefehleAbwartenAsync(IEnumerable<ICommand?> befehle)
    {
        var laufende = befehle.OfType<IAsyncRelayCommand>().Select(b => b.ExecutionTask).OfType<Task>();
        await Task.WhenAll(laufende)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
    }
}
