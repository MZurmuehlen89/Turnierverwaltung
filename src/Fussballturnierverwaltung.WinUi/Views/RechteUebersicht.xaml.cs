using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Die Tabelle „Was darf welche Rolle?“ (#659) unter der Zuordnungsliste.</summary>
public sealed partial class RechteUebersicht : UserControl
{
    /// <summary>Die <see cref="Benutzergruppe"/>, deren Spalte markiert ist, oder null.</summary>
    public static readonly DependencyProperty HervorgehobenProperty = DependencyProperty.Register(
        nameof(Hervorgehoben), typeof(object), typeof(RechteUebersicht),
        new PropertyMetadata(null, (d, _) => ((RechteUebersicht)d).Markieren()));

    public RechteUebersicht()
    {
        InitializeComponent();
        Aufklapper.Header = RechteUebersichtDaten.TITEL;
        Aufbauen();
    }

    public object? Hervorgehoben
    {
        get => GetValue(HervorgehobenProperty);
        set => SetValue(HervorgehobenProperty, value);
    }

    private void Aufbauen()
    {
        ZeileAnlegen("Aktion", RechteUebersichtDaten.Rollen, FontWeights.SemiBold);
        foreach (var modul in RechteUebersichtDaten.Module)
        {
            ZeileAnlegen(modul.Name, [], FontWeights.SemiBold);
            foreach (var zeile in modul.Zeilen)
                ZeileAnlegen(zeile.Aktion, zeile.Darf.Select(d => d ? "ja" : "–").ToList(), FontWeights.Normal);
        }
        Grid.SetRowSpan(Markierung, Tabelle.RowDefinitions.Count);
    }

    /// <summary>Ohne Zellen ist es die Überschrift eines Moduls, sie läuft über alle Spalten.</summary>
    private void ZeileAnlegen(string text, IReadOnlyList<string> zellen, Windows.UI.Text.FontWeight gewicht)
    {
        int zeile = Tabelle.RowDefinitions.Count;
        Tabelle.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var erste = Zelle(text, zeile, 0, gewicht);
        erste.HorizontalAlignment = HorizontalAlignment.Left;
        if (zellen.Count == 0) Grid.SetColumnSpan(erste, Tabelle.ColumnDefinitions.Count);
        for (int spalte = 0; spalte < zellen.Count; spalte++)
            Zelle(zellen[spalte], zeile, spalte + 1, gewicht);
    }

    private TextBlock Zelle(string text, int zeile, int spalte, Windows.UI.Text.FontWeight gewicht)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 12,
            FontWeight = gewicht,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 3, 0, 3),
        };
        Grid.SetRow(block, zeile);
        Grid.SetColumn(block, spalte);
        Tabelle.Children.Add(block);
        return block;
    }

    private void Markieren()
    {
        Markierung.Visibility = Hervorgehoben is Benutzergruppe ? Visibility.Visible : Visibility.Collapsed;
        // Spalte 0 ist die Aktion, dahinter die Gruppen in ihrer Reihenfolge
        if (Hervorgehoben is Benutzergruppe gruppe) Grid.SetColumn(Markierung, (int)gruppe + 1);
    }
}
