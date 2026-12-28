using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly INavigationService _navigation;
    private readonly ThemeService _themeService;

    [ObservableProperty]
    private bool _istDunkelModus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatRibbonBereich))]
    [NotifyPropertyChangedFor(nameof(RibbonTabTitel))]
    [NotifyPropertyChangedFor(nameof(RibbonNeuBefehl))]
    [NotifyPropertyChangedFor(nameof(HatNeuKnopf))]
    [NotifyPropertyChangedFor(nameof(RibbonSpeichernBefehl))]
    [NotifyPropertyChangedFor(nameof(RibbonAbbrechenBefehl))]
    [NotifyPropertyChangedFor(nameof(RibbonLoeschenBefehl))]
    [NotifyPropertyChangedFor(nameof(RibbonZusatzGruppen))]
    [NotifyPropertyChangedFor(nameof(RibbonNeuUnterpunkte))]
    [NotifyPropertyChangedFor(nameof(HatStandardAktionen))]
    [NotifyPropertyChangedFor(nameof(HatLoeschenAktion))]
    [NotifyPropertyChangedFor(nameof(AktuellesBereichsbild))]
    private ViewModelBase? _aktuellesViewModel;

    /// <summary>Hintergrundbild des Inhaltsbereichs (#269): Dateiname ohne Endung, <c>null</c> ohne Bild.</summary>
    public string? AktuellesBereichsbild => (AktuellesViewModel as IHatBereichsbild)?.Bereichsbild;

    public bool HatRibbonBereich => AktuellesViewModel is IRibbonAware ribbonAware
        && (ribbonAware.HatStandardAktionen || ribbonAware.HatLoeschenAktion || ribbonAware.RibbonZusatzGruppen.Count > 0);
    public string RibbonTabTitel => (AktuellesViewModel as IRibbonAware)?.RibbonTabTitel ?? string.Empty;
    public ICommand? RibbonNeuBefehl => (AktuellesViewModel as IRibbonAware)?.NeuBefehl;
    public ICommand? RibbonSpeichernBefehl => (AktuellesViewModel as IRibbonAware)?.SpeichernBefehl;
    public ICommand? RibbonAbbrechenBefehl => (AktuellesViewModel as IRibbonAware)?.AbbrechenBefehl;
    public ICommand? RibbonLoeschenBefehl => (AktuellesViewModel as IRibbonAware)?.LoeschenBefehl;
    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen => (AktuellesViewModel as IRibbonAware)?.RibbonZusatzGruppen ?? [];
    public IReadOnlyList<RibbonAktion> RibbonNeuUnterpunkte => (AktuellesViewModel as IRibbonAware)?.NeuUnterpunkte ?? [];
    public bool HatStandardAktionen => (AktuellesViewModel as IRibbonAware)?.HatStandardAktionen ?? false;
    /// <summary>Für die WinUI: Ein Knopf ohne Befehl sähe benutzbar aus (#859, Turnierteam).</summary>
    public bool HatNeuKnopf => HatStandardAktionen && RibbonNeuBefehl is not null;
    public bool HatLoeschenAktion   => (AktuellesViewModel as IRibbonAware)?.HatLoeschenAktion ?? false;

    /// <summary>Hat die offene Seite ungespeicherte Änderungen? Das Web warnt damit vor Neuladen und Schließen des Tabs
    /// (#794 K3). Bei jedem Lesen neu ermittelt, ohne eigene Änderungsmeldung: Die Seiten melden die Eigenschaft nicht,
    /// nur die Felder dahinter (<c>IsDirty</c>, <c>FormularAktiv</c>).</summary>
    public bool HatUngespeicherteAenderungen =>
        AktuellesViewModel is IHatUngespeicherteAenderungen { HatUngespeicherteAenderungen: true };

    /// <summary>Soll das Web vor Neuladen und Schließen des Tabs warnen? Auch bei Eingaben, die nicht als ungespeichert
    /// angezeigt werden (#800).</summary>
    public bool WarntVorSchliessen =>
        HatUngespeicherteAenderungen || AktuellesViewModel is IVerlierbareEingaben { HatVerlierbareEingaben: true };

    public ObservableCollection<NavigationsGruppe> NavigationsGruppen { get; } = [];

    public MainViewModel(INavigationService navigation, ThemeService themeService, INavigationsMenue menue,
        IAktuellerBenutzer benutzer)
    {
        _navigation = navigation;
        _themeService = themeService;
        IstDunkelModus = _themeService.AktuellerModus == ThemeModus.Dunkel;

        _navigation.AktuellesViewModelGeaendert += (_, _) => AufAktuellesViewModelGeaendert();

        foreach (var gruppe in Sichtbare(menue.Erstellen(navigation), benutzer.Aktuell))
            NavigationsGruppen.Add(gruppe);
    }

    /// <summary>Einträge ohne das nötige Recht fehlen (#659 K7); eine leere Gruppe entfällt.</summary>
    private static IEnumerable<NavigationsGruppe> Sichtbare(IEnumerable<NavigationsGruppe> gruppen, Benutzer benutzer) =>
        gruppen.Select(g => new NavigationsGruppe
        {
            Titel = g.Titel,
            Eintraege = [.. g.Eintraege.Where(e => e.Braucht is not { } recht || benutzer.DarfIrgendwo(recht))],
        }).Where(g => g.Eintraege.Count > 0);

    private void AufAktuellesViewModelGeaendert()
    {
        if (AktuellesViewModel is not null)
            AktuellesViewModel.PropertyChanged -= OnAktuellesViewModelPropertyChanged;
        AktuellesViewModel = _navigation.AktuellesViewModel;
        if (AktuellesViewModel is not null)
            AktuellesViewModel.PropertyChanged += OnAktuellesViewModelPropertyChanged;
    }

    // Genau der Eintrag der offenen Seite ist markiert – auch bei Navigation aus dem Code (#269 K9)
    partial void OnAktuellesViewModelChanged(ViewModelBase? value)
    {
        foreach (var eintrag in NavigationsGruppen.SelectMany(g => g.Eintraege))
            eintrag.IstAktiv = value is not null && eintrag.ZielTyp == value.GetType();
    }

    [RelayCommand]
    private void ThemeUmschalten()
    {
        _themeService.Umschalten();
        IstDunkelModus = _themeService.AktuellerModus == ThemeModus.Dunkel;
    }

    private void OnAktuellesViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IVerlierbareEingaben.HatVerlierbareEingaben))
            OnPropertyChanged(nameof(WarntVorSchliessen));

        if (e.PropertyName is nameof(IRibbonAware.RibbonTabTitel) or
                               nameof(IRibbonAware.NeuBefehl) or
                               nameof(IRibbonAware.SpeichernBefehl) or
                               nameof(IRibbonAware.AbbrechenBefehl) or
                               nameof(IRibbonAware.LoeschenBefehl) or
                               nameof(IRibbonAware.RibbonZusatzGruppen) or
                               nameof(IRibbonAware.NeuUnterpunkte) or
                               nameof(IRibbonAware.HatStandardAktionen) or
                               nameof(IRibbonAware.HatLoeschenAktion) or
                               nameof(IHatBereichsbild.Bereichsbild))
        {
            OnPropertyChanged(nameof(AktuellesBereichsbild));
            OnPropertyChanged(nameof(HatRibbonBereich));
            OnPropertyChanged(nameof(RibbonTabTitel));
            OnPropertyChanged(nameof(RibbonNeuBefehl));
            OnPropertyChanged(nameof(HatNeuKnopf));
            OnPropertyChanged(nameof(RibbonSpeichernBefehl));
            OnPropertyChanged(nameof(RibbonAbbrechenBefehl));
            OnPropertyChanged(nameof(RibbonLoeschenBefehl));
            OnPropertyChanged(nameof(RibbonZusatzGruppen));
            OnPropertyChanged(nameof(RibbonNeuUnterpunkte));
            OnPropertyChanged(nameof(HatStandardAktionen));
            OnPropertyChanged(nameof(HatLoeschenAktion));
        }
    }
}
