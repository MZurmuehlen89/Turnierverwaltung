using CommunityToolkit.Mvvm.Input;
using Microsoft.AspNetCore.Components;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Web.Bindung;

/// <summary>Basis für Komponenten, die ein ViewModel anzeigen (#794). Jede Änderung im ViewModel (Eigenschaft,
/// Sammlung, CanExecute) plant <b>ein</b> Neuzeichnen: <c>InvokeAsync</c> bringt es auf den Kontext der Sitzung,
/// <c>Task.Yield</c> schiebt es hinter die laufende synchrone Arbeit, damit ein Befehl, der zehn Eigenschaften setzt,
/// nicht zehnmal zeichnet. Beim Wechsel des ViewModels und beim Entfernen meldet sie sich ab.</summary>
public abstract class VmKomponente<TViewModel> : ComponentBase, IDisposable where TViewModel : class
{
    private VmBeobachter? _beobachter;
    private TViewModel? _beobachtet;
    private bool _geplant;
    private bool _entfernt;

    [Parameter, EditorRequired] public TViewModel ViewModel { get; set; } = null!;

    /// <summary>Wie tief Kind-ViewModels, Sammlungen und deren Einträge beobachtet werden.</summary>
    protected virtual int Beobachtungstiefe => 3;

    /// <summary>Gibt die Eltern-Komponente dasselbe ViewModel erneut herein, zeichnet diese Komponente nicht mit: Blazor
    /// hielte einen Objekt-Parameter sonst immer für geändert. Neu gezeichnet wird über den eigenen Beobachter.</summary>
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (_beobachtet is not null && parameters.TryGetValue<TViewModel>(nameof(ViewModel), out var viewModel)
            && ReferenceEquals(viewModel, _beobachtet) && parameters.ToDictionary().Count == 1)
            return Task.CompletedTask;
        return base.SetParametersAsync(parameters);
    }

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_beobachtet, ViewModel)) return;
        _beobachter?.Dispose();
        _beobachtet = ViewModel;
        _beobachter = new VmBeobachter(ViewModel, NeuZeichnenPlanen, Beobachtungstiefe);
    }

    /// <summary>Plant ein Neuzeichnen; auch für Änderungen, die eine abgeleitete Komponente selbst abonniert
    /// (<see cref="Beobachtungsgruppe"/>).</summary>
    protected void NeuZeichnenPlanen()
    {
        if (_geplant || _entfernt) return;
        _geplant = true;
        _ = InvokeAsync(async () =>
        {
            await Task.Yield();
            _geplant = false;
            // Zwischen Planen und Zeichnen kann die Seite verlassen oder die Sitzung beendet worden sein
            if (!_entfernt) StateHasChanged();
        });
    }

    /// <summary>Führt einen Befehl des ViewModels aus und wartet bei asynchronen Befehlen auf das Ende.</summary>
    protected static async Task AusfuehrenAsync(ICommand? befehl, object? parameter = null)
    {
        if (befehl is null || !befehl.CanExecute(parameter)) return;
        if (befehl is IAsyncRelayCommand asynchron) await asynchron.ExecuteAsync(parameter);
        else befehl.Execute(parameter);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Abgeleitete Komponenten geben hier eigene Abonnements frei und rufen die Basis auf.</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing) return;
        _entfernt = true;
        _beobachter?.Dispose();
        _beobachter = null;
    }
}
