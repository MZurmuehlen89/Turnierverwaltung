using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Web.Bindung;

/// <summary>Spike #789, Frage b): Basis für Komponenten, die ein ViewModel anzeigen. Jede Änderung im ViewModel
/// (Eigenschaft, Sammlung, CanExecute) plant <b>ein</b> Neuzeichnen: <c>InvokeAsync</c> bringt es auf den
/// Sitzungskontext, <c>Task.Yield</c> schiebt es hinter die laufende synchrone Arbeit, damit ein Befehl, der zehn
/// Eigenschaften setzt, nicht zehnmal zeichnet. Beim Wechsel des ViewModels und beim Entfernen wird abgemeldet.</summary>
public abstract class VmKomponente<TViewModel> : ComponentBase, IDisposable where TViewModel : class
{
    private VmBeobachter? _beobachter;
    private TViewModel? _beobachtet;
    private bool _geplant;

    [Parameter, EditorRequired] public TViewModel ViewModel { get; set; } = null!;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_beobachtet, ViewModel)) return;
        _beobachter?.Dispose();
        _beobachtet = ViewModel;
        _beobachter = new VmBeobachter(ViewModel, NeuZeichnenPlanen);
    }

    protected override void OnAfterRender(bool firstRender) => SpikeZaehler.Gerendert(GetType().Name);

    private void NeuZeichnenPlanen()
    {
        if (_geplant) return;
        _geplant = true;
        _ = InvokeAsync(async () =>
        {
            await Task.Yield();
            _geplant = false;
            StateHasChanged();
        });
    }

    /// <summary>Führt einen Befehl des ViewModels aus und wartet bei asynchronen Befehlen auf das Ende.</summary>
    protected static async Task Ausfuehren(System.Windows.Input.ICommand? befehl, object? parameter = null)
    {
        if (befehl is null || !befehl.CanExecute(parameter)) return;
        if (befehl is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand asyncBefehl) await asyncBefehl.ExecuteAsync(parameter);
        else befehl.Execute(parameter);
    }

    public virtual void Dispose()
    {
        _beobachter?.Dispose();
        _beobachter = null;
        GC.SuppressFinalize(this);
    }
}
