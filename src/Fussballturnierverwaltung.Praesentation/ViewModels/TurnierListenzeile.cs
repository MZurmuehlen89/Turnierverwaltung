using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Eine sichtbare Zeile der gruppierten Turnierliste (#551): ein Gruppenkopf (Kategorie oder Wettbewerb) oder ein
/// Turnier. Die Zeilen bleiben über jede Änderung dieselben Objekte, sonst verlöre die ListView ihre Auswahl.</summary>
public sealed class TurnierListenzeile : ObservableObject
{
    /// <summary>Kennung der Zeile über Neuladen hinweg: Gruppenschlüssel bzw. Turnier-Id.</summary>
    public required string Schluessel { get; init; }

    public TurnierInstanz? Turnier { get; set => SetProperty(ref field, value); }

    /// <summary>0 = Kategorie, 1 = Wettbewerb oder einzelnes Turnier, 2 = Turnier in einem Wettbewerb.</summary>
    public int Ebene { get; set => SetProperty(ref field, value); }

    public string Titel { get; set => SetProperty(ref field, value); } = "";
    public string Untertitel
    {
        get;
        set { if (SetProperty(ref field, value)) OnPropertyChanged(nameof(HatUntertitel)); }
    } = "";

    public bool HatUntertitel => Untertitel.Length > 0;

    /// <summary>Anzahl der Turniere einer Gruppe.</summary>
    public int Anzahl { get; set => SetProperty(ref field, value); }

    public bool Aufgeklappt { get; set => SetProperty(ref field, value); }

    public bool IstGruppe => Turnier is null;

    internal void Uebernehmen(TurnierListenzeile stand)
    {
        Turnier = stand.Turnier;
        Ebene = stand.Ebene;
        Titel = stand.Titel;
        Untertitel = stand.Untertitel;
        Anzahl = stand.Anzahl;
        Aufgeklappt = stand.Aufgeklappt;
    }

    // #778: ToString() ist der UIA-Name eines noch nicht angezeigten Eintrags
    public override string ToString() => Turnier?.ToString() ?? Titel;
}
