using System.Windows.Input;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Seite „Web-Zugang“ (#52, K3): Schalter, Stand des Web-Servers und seine Adresse. Den Zustand hält
/// <see cref="WebZugang"/>, weil der Server unabhängig von der Seite läuft; dessen Änderungen gelten hier für alle
/// Eigenschaften. Die Freigabe im Netz hat ihr eigenes ViewModel (<see cref="Netzwerk"/>).</summary>
public sealed class WebZugangViewModel : ViewModelBase, IRibbonAware, IHatBereichsbild, IDisposable
{
    private readonly WebZugang _zugang;
    private readonly AdministratorLink _link;

    public WebZugangViewModel(WebZugang zugang, AdministratorLink link, NetzfreigabeViewModel netzwerk)
    {
        Netzwerk = netzwerk;
        _zugang = zugang;
        _link = link;
        _zugang.Geaendert += AllesMelden;
    }

    public NetzfreigabeViewModel Netzwerk { get; }

    public override Task AktivierenAsync() => Netzwerk.PruefenAsync();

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
    public string? Fehlermeldung => _zugang.Fehlermeldung;

    /// <summary>Meldet den Browser als Administrator an (#658). Je Klick ein neuer: Er gilt einmal und nur kurz, deshalb
    /// eine Methode und keine Eigenschaft zum Binden.</summary>
    public Uri? NeuerAnmeldelink() => _zugang.Adresse is { } adresse ? _link.Ausstellen(new Uri(adresse)) : null;

    // ── IRibbonAware ──────────────────────────────

    public string RibbonTabTitel => "Web-Zugang";
    public string? Bereichsbild => "bereich-wartung";
    public ICommand? NeuBefehl => null;
    public ICommand? SpeichernBefehl => null;
    public ICommand? AbbrechenBefehl => null;
    public ICommand? LoeschenBefehl => null;
    public bool HatStandardAktionen => false;
    public bool HatLoeschenAktion => false;

    public void Dispose()
    {
        _zugang.Geaendert -= AllesMelden;
        Netzwerk.Dispose();
    }

    private void AllesMelden(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
