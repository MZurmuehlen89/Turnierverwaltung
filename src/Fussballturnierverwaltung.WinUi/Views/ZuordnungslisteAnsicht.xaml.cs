using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Zuordnungen mit Rolle (#847), DataContext ist ein <c>ZuordnungslisteViewModel</c>.</summary>
public sealed partial class ZuordnungslisteAnsicht : UserControl
{
    public static readonly DependencyProperty GegenstueckProperty = DependencyProperty.Register(
        nameof(Gegenstueck), typeof(string), typeof(ZuordnungslisteAnsicht),
        new PropertyMetadata("", (d, _) => ((ZuordnungslisteAnsicht)d).Beschriften()));

    public ZuordnungslisteAnsicht() => InitializeComponent();

    /// <summary>„Turnier“ oder „Benutzer“: was die erste Spalte zeigt.</summary>
    public string Gegenstueck
    {
        get => (string)GetValue(GegenstueckProperty);
        set => SetValue(GegenstueckProperty, value);
    }

    private void Beschriften()
    {
        bool turnier = Gegenstueck == "Turnier";
        Ueberschrift.Text = Gegenstueck;
        LeerText.Text = turnier ? "Noch keinem Turnier zugeordnet." : "Noch niemand im Team.";
        KeineKandidaten.Text = turnier ? "Keine weiteren Turniere." : "Keine weiteren aktiven Benutzer.";
    }
}
