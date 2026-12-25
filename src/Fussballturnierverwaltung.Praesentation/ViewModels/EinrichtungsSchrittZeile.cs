using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Einstellungen;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public enum SchrittZustand
{
    Offen,
    Laeuft,
    Fertig,
    Fehlgeschlagen
}

/// <summary>Ein Schritt der Einrichtung in der Anzeige des Startfensters (#52).</summary>
public partial class EinrichtungsSchrittZeile(EinrichtungsSchritt schritt, string text) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstOffen), nameof(IstLaufend), nameof(IstFertig), nameof(IstFehlgeschlagen))]
    private SchrittZustand _zustand;

    public EinrichtungsSchritt Schritt { get; } = schritt;
    public string Text { get; } = text;

    public bool IstOffen => Zustand == SchrittZustand.Offen;
    public bool IstLaufend => Zustand == SchrittZustand.Laeuft;
    public bool IstFertig => Zustand == SchrittZustand.Fertig;
    public bool IstFehlgeschlagen => Zustand == SchrittZustand.Fehlgeschlagen;
}
