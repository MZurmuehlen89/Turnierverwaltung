using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Reiter „Turnierteam“ von <see cref="TurnierlisteViewModel"/> (#847): wer mit welcher Rolle zum Turnier gehört.
/// Für den App-Administrator und die Turnierleitung des Turniers (#659), bei Vorlagen ohne Inhalt. Jede Änderung speichert
/// sofort.</summary>
public sealed class TurnierteamViewModel(IAktuellerBenutzer benutzer, ZuordnungslisteViewModel liste)
    : ViewModelBase, IRibbonAware
{
    public const string VORLAGE_HINWEIS = "Vorlagen haben kein Turnierteam.";

    public ZuordnungslisteViewModel Liste { get; } = liste;

    private const string NICHT_DEINES = "Das Turnierteam verwaltet die Turnierleitung dieses Turniers.";

    /// <summary>Den Reiter bekommt, wer irgendein Team verwaltet.</summary>
    public bool IstAngeboten => benutzer.Aktuell.DarfIrgendwo(Berechtigung.HelferZuordnen);

    /// <summary>Steht statt der Liste da; <c>null</c>, wenn es ein Team gibt.</summary>
    public string? Hinweis { get; private set => SetProperty(ref field, value); } = "Bitte zuerst ein Turnier auswählen.";

    public string RibbonTabTitel => "Turnierteam";
    public ICommand? NeuBefehl => null;
    public ICommand? SpeichernBefehl => null;
    public ICommand? AbbrechenBefehl => null;
    public ICommand? LoeschenBefehl => null;
    public bool HatStandardAktionen => false;
    public bool HatLoeschenAktion => false;

    /// <summary>Ruft nur, wer den DbContext-Schutz der Seite hält.</summary>
    public async Task InstanzSetzenAsync(TurnierInstanz? instanz)
    {
        Liste.Leeren();
        if (!IstAngeboten) return;
        Hinweis = instanz switch
        {
            null => "Bitte zuerst ein Turnier auswählen.",
            { Status: TurnierStatus.Vorlage } => VORLAGE_HINWEIS,
            _ when !benutzer.Aktuell.Darf(Berechtigung.HelferZuordnen, instanz.Id) => NICHT_DEINES,
            _ => null,
        };
        if (Hinweis is null) await Liste.AmTurnierAsync(instanz!.Id);
    }
}
