using CommunityToolkit.Mvvm.Input;
using Bunit;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>bUnit-Umgebung für Komponenten der Web-Oberfläche (#794): derselbe Objektgraph wie
/// <see cref="WebUmgebung"/>, die Komponenten rendern wie in einer Sitzung. JS-Aufrufe zeichnet bUnit auf; im lockeren
/// Modus brauchen die der Bibliothek (MudBlazor) keine Einrichtung.</summary>
internal static class KomponentenUmgebung
{
    public static BunitContext Erstellen(Action<IServiceCollection>? anpassen = null)
    {
        var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        WebUmgebung.Registrieren(kontext.Services);
        // Hier meldet kein Wurzel-Bauteil an: Jeder Scope ist von Anfang an der des Administrators
        kontext.Services.AddBenutzer(Benutzer.Administrator);
        anpassen?.Invoke(kontext.Services);
        return kontext;
    }

    /// <summary>Jeder Scope ist von Anfang an der des <paramref name="benutzer"/> (#658).</summary>
    public static IServiceCollection AddBenutzer(this IServiceCollection dienste, Benutzer benutzer) =>
        dienste.AddScoped(_ =>
        {
            var sitzungsBenutzer = new SitzungsBenutzer();
            sitzungsBenutzer.Setzen(benutzer);
            return sitzungsBenutzer;
        });

    /// <summary>Ein Menü aus <see cref="BearbeitbareSeite"/> („Erste“) und <see cref="LeereSeite"/> („Zweite“).</summary>
    public static IServiceCollection AddTestmenue(this IServiceCollection dienste) =>
        dienste.AddTransient<BearbeitbareSeite>().AddTransient<LeereSeite>().AddSingleton<INavigationsMenue, Testmenue>();
}

/// <summary>Zwei Seiten für die Tests der Shell: Menü „Test“ mit „Erste“ und „Zweite“.</summary>
internal sealed class Testmenue : INavigationsMenue
{
    public IReadOnlyList<NavigationsGruppe> Erstellen(INavigationService navigation) =>
    [
        new()
        {
            Titel = "Test",
            Eintraege =
            [
                NavigationsEintrag.Erstellen<BearbeitbareSeite>(navigation, "Erste", "Erste"),
                NavigationsEintrag.Erstellen<LeereSeite>(navigation, "Zweite", "Zweite"),
            ],
        },
    ];
}

/// <summary>Eine Seite mit Befehlsleiste, deren ungespeicherte Änderungen der Test schaltet.</summary>
internal sealed class BearbeitbareSeite(IAktuellerBenutzer benutzer)
    : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen
{
    private readonly RelayCommand _befehl = new(() => { });
    private bool _geaendert;

    /// <summary>Wie ein Formular: Die Seite meldet das Feld, nicht <see cref="HatUngespeicherteAenderungen"/>.</summary>
    public bool Geaendert
    {
        get => _geaendert;
        set => SetProperty(ref _geaendert, value);
    }

    public bool HatUngespeicherteAenderungen => Geaendert;
    public string RibbonTabTitel => "Erste";
    public ICommand? NeuBefehl => Aenderbar;
    public ICommand? SpeichernBefehl => Aenderbar;
    public ICommand? AbbrechenBefehl => Aenderbar;
    public ICommand? LoeschenBefehl => Aenderbar;

    /// <summary>Wie die echten Seiten: Wer nur lesen darf, bekommt keinen Befehl zum Ändern (#659).</summary>
    private RelayCommand? Aenderbar => benutzer.Aktuell.NurLesen ? null : _befehl;

    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen =>
    [
        new()
        {
            Header = "Test",
            Aktionen =
            [
                new RibbonAktion { Header = "Ansehen", AutomationId = "Befehlsleiste.Ansehen" },
                .. benutzer.Aktuell.NurLesen
                    ? []
                    : new[] { new RibbonAktion { Header = "Ändern", AutomationId = "Befehlsleiste.Aendern" } },
            ],
        },
    ];
}

internal sealed class LeereSeite : ViewModelBase;
