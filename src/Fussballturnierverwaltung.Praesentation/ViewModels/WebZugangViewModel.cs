using System.Windows.Input;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Seite „Web-Zugang“ (#52, K3): Schalter, Stand des Web-Servers und seine Adresse. Den Zustand hält
/// <see cref="WebZugang"/>, weil der Server unabhängig von der Seite läuft; dessen Änderungen gelten hier für alle
/// Eigenschaften.</summary>
public sealed class WebZugangViewModel : ViewModelBase, IRibbonAware, IHatBereichsbild, IDisposable
{
    private readonly WebZugang _zugang;

    public WebZugangViewModel(WebZugang zugang)
    {
        _zugang = zugang;
        _zugang.Geaendert += AllesMelden;
    }

    public bool Eingeschaltet
    {
        get => _zugang.IstEingeschaltet;
        set
        {
            // Der Schalter meldet auch die Stellung zurück, die er gerade erst bekommen hat
            if (value != _zugang.IstEingeschaltet)
                _ = value ? _zugang.EinschaltenAsync() : _zugang.AusschaltenAsync();
        }
    }

    public bool Startet => _zugang.Zustand == WebZugangZustand.Startet;
    public bool IstBereit => _zugang.Zustand == WebZugangZustand.Bereit;
    public string? Adresse => _zugang.Adresse;
    public Uri? AdresseAlsUri => _zugang.Adresse is { } adresse ? new Uri(adresse) : null;
    public string? Fehlermeldung => _zugang.Fehlermeldung;

    // ── IRibbonAware ──────────────────────────────

    public string RibbonTabTitel => "Web-Zugang";
    public string? Bereichsbild => "bereich-wartung";
    public ICommand? NeuBefehl => null;
    public ICommand? SpeichernBefehl => null;
    public ICommand? AbbrechenBefehl => null;
    public ICommand? LoeschenBefehl => null;
    public bool HatStandardAktionen => false;
    public bool HatLoeschenAktion => false;

    public void Dispose() => _zugang.Geaendert -= AllesMelden;

    private void AllesMelden(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
